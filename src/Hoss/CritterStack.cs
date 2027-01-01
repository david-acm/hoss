using Hoss.Domain;
using Hoss.Features.Bots;
using Hoss.Features.DealHand;
using Hoss.Features.FeedbackInbox;
using Hoss.Features.GetFeatures;
using Hoss.Features.LeaveGame;
using Hoss.Keys;
using Hoss.Tables;
using Hoss.Telemetry;
using JasperFx.Events;
using JasperFx.Events.Projections;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Polecat;
using Wolverine;
using Wolverine.Persistence.Durability;
using Wolverine.Polecat;

namespace Hoss;

public static class CritterStack
{
  /// <summary>
  /// How often Wolverine looks for stored messages that wait, lost ones included. Its default is 5 s; these looks were half
  /// of what a server nobody plays on got from its database (docs/telemetry.md#a-quiet-server). A lost message takes two of
  /// them (one releases it, the next hands it out), so a table waits for it up to 30 s and twice this long.
  /// </summary>
  public static readonly TimeSpan StoredMessagesPoll = TimeSpan.FromSeconds(10);

  /// <summary>How often Wolverine looks for what a stopped server left. Its default is 5 s (same doc).</summary>
  public static readonly TimeSpan StoppedServersPoll = TimeSpan.FromSeconds(30);

  /// <summary>
  /// The whole write/read path: Polecat as the SQL Server event store with <see cref="HossGame"/> as an
  /// Inline self-aggregating snapshot, backing Wolverine's outbox; Wolverine discovers the slices here.
  /// </summary>
  public static IServiceCollection AddHoss(this IServiceCollection services, string connectionString)
  {
    services
      .AddPolecat(opts =>
      {
        opts.Connection(ServerlessResume.WithRetries(connectionString));   // rides out an auto-paused database (#96)
        opts.DatabaseSchemaName = "hoss";
        opts.Events.StreamIdentity = StreamIdentity.AsString;            // "hoss-{code}"
        opts.Projections.Snapshot<HossGame>(SnapshotLifecycle.Inline);   // read-your-own-writes, no daemon
        // The owner's feedback inbox: one document per feedback-{id} stream, paged newest first by its index.
        opts.Projections.Add<FeedbackNoteProjection>(ProjectionLifecycle.Inline);
        opts.Schema.For<FeedbackNote>().Index(n => n.SubmittedAt);
        // ASP.NET Core Data Protection's keys (Keys/KeyStorage, #295): one document per key, kept across restarts.
        opts.Schema.For<ProtectionKey>();
        // Removing a name on request (docs/data-requests.md): a join's name masked to the removal's placeholder. Applied
        // only by PlayerRedaction's masking pass, to the one person's joins; outside it the rules change nothing.
        opts.Events.AddMaskingRuleForProtectedInformation<HossEvents.V1.PlayerJoined>(e => DataRequests.Redaction.Mask(e, DataRequests.Redaction.Current));
        opts.Events.AddMaskingRuleForProtectedInformation<HossEvents.V2.PlayerJoinedV2>(e => DataRequests.Redaction.Mask(e, DataRequests.Redaction.Current));
      })
      // Polecat does NOT create pc_streams/pc_events lazily on FetchForWriting (unlike Marten), so a
      // [WriteAggregate] on a fresh database fails with "Invalid object name". Build everything at startup.
      .ApplyAllDatabaseChangesOnStartup()
      .IntegrateWithWolverine();

    // Data Protection's keys in the database, not the container (Keys/KeyStorage, #295).
    services.AddHossDataProtection();

    // One log line per game milestone, after the commit, whoever appended (docs/telemetry.md).
    services.ConfigurePolecat((sp, opts) => opts.Listeners.Add(new GameMilestones(sp.GetRequiredService<ILogger<GameMilestones>>())));

    // How many tables are in play, and the door for a new one (docs/table-limits.md): counted after each commit, in memory.
    services.AddSingleton<TablesInPlay>();
    services.AddSingleton<Features.TablesFull>();
    services.ConfigurePolecat((sp, opts) => opts.Listeners.Add(sp.GetRequiredService<TablesInPlay>()));
    services.AddHostedService<TablesRestore>();   // after AddPolecat's schema, before the web server listens

    // How long the others have to answer a Hoss (docs/hoss-answer-time.md), method-injected into the bid and the bot's turn.
    services.AddSingleton<Features.PlaceBid.HossAnswerTime>();
    services.AddHostedService(sp => sp.GetRequiredService<Features.PlaceBid.HossAnswerTime>());   // logs it when it changes

    // A player who closed or minimized the game for too long counts as having left (docs/away.md): fed by the pages through the
    // hub, and by the commits that can start a game someone went away from in its lobby.
    services.AddSingleton<AwayTime>();
    services.AddSingleton<AwayLeaver>();
    services.AddSingleton(sp => new AwaySeats(sp.GetRequiredService<AwayTime>(), sp.GetRequiredService<TimeProvider>(),
      sp.GetRequiredService<AwayLeaver>().LeaveAsync, sp.GetRequiredService<AwayLeaver>().ComeBackAsync, sp.GetService<IHostApplicationLifetime>()?.ApplicationStopping ?? default));
    services.ConfigurePolecat((sp, opts) => opts.Listeners.Add(sp.GetRequiredService<AwaySeats>()));

    // GameChangedHandler pushes through IHubContext<GameHub>; the host maps the hub at /hubs/game.
    services.AddSignalR();
    // Quick reactions: one per seat per 3 s, remembered in memory (Realtime/GameHub.React).
    services.TryAddSingleton(TimeProvider.System);
    services.AddSingleton<Realtime.ReactionThrottle>();
    services.AddSingleton<Features.Usage.UsageThrottle>();
    services.AddSingleton<RateLimits.RequestBudget>();       // the rate limits' counts (docs/decisions/0012-rate-limits.md)
    services.AddSingleton<RateLimits.LiveConnections>();     // the live connections each client holds (same ADR)
    services.AddSingleton<Features.GetAppVersion.AppVersionCeiling>();   // caps the update prompts at the App Store's version (#414)
    services.AddSingleton<Features.GetGame.AdviceCache>();   // Hard's advice per game, version and seat (ADR 0010)
    services.AddSingleton<TurnMetrics>();                    // per-turn think-time histogram (docs/telemetry.md)
    services.AddSingleton<BotMetrics>();                     // bot lateness and queue wait (docs/telemetry.md)
    services.AddSingleton<HubMetrics>();                     // the game hub's live connections (docs/telemetry.md)

    // Data requests (docs/data-requests.md): run by the redact-player and remove-feedback commands, never over HTTP.
    services.AddSingleton<DataRequests.PlayerRedaction>();
    services.AddSingleton<DataRequests.FeedbackRemoval>();

    services.AddSingleton(new Shuffler(Random.Shared));   // the deal's randomness, method-injected into DealHand

    // Bots: how long a bot waits before it moves (the "Bots" section; docs/decisions/0003-bots.md).
    services.AddOptions<BotSettings>().BindConfiguration(BotSettings.Section);
    services.AddSingleton(new BotPace(Random.Shared));   // the thinking time's randomness, method-injected into BotDriverHandler
    // LEARN TO PLAY: the tables whose bots wait while the learner reads (Realtime/GameHub.HoldForLesson), in memory.
    services.AddSingleton<LessonHolds>();
    services.AddSingleton<SummaryReadiness>();

    // The feature flags now (docs/feature-flags.md): Hoss.Web keeps them up to date; GET /api/features answers with them.
    services.AddSingleton(new FeatureFlags());

    // The feedback inbox's key (Feedback:InboxKey, a Container App secret); unset keeps the inbox off.
    services.AddOptions<FeedbackInboxSettings>().BindConfiguration(FeedbackInboxSettings.Section);

    services.AddWolverine(opts =>
    {
      opts.Policies.AutoApplyTransactions();
      opts.Discovery.IncludeAssembly(typeof(CritterStack).Assembly);

      // #91: a failed push, bot-driver run or bot turn is retried, not dead-lettered on its first throw.
      opts.Policies.Add(new GameMessageRetries());

      // #91 (owner decision): the local queues (the push, the bot driver, the bot turn) are durable. Each envelope is
      // stored in Wolverine's own tables in the hoss schema inside the command's transaction, so a change that committed
      // but was not yet pushed (or a bot not yet driven) survives the process stopping and is handled by the next node.
      // Cost: one inbox row per handler inserted in the command's existing transaction, marked handled afterwards; measured
      // locally (300 joins, warm host, SQL Server 2025 container) p50 8.1 -> 10.1 ms, p95 15.0 -> 14.6-20.2 ms. Recovery
      // runs on the looks below and Wolverine's heartbeat: up to about 45 s after a graceful stop, about 75 s after a crash
      // (stale-node ejection).
      opts.Policies.UseDurableLocalQueues();

      // Wolverine's count of those stored messages, every 5 s, is off: nothing here reads it, and it always failed first.
      // It asks sys.dm_db_partition_stats, which needs a right the app's database user hasn't got (VIEW DATABASE STATE,
      // infra/sql/grant-app-identity.sql), then counts row by row instead. Storing, sending, retrying and recovering the
      // messages don't use the count. What says that messages pile up: docs/telemetry.md#waiting-messages.
      opts.Durability.DurabilityMetricsEnabled = false;

      // A save can land and still look failed (the connection drops as SQL Server commits). Its messages are then stored as
      // this server's own, but nobody queued them, and no table hears of the change or gets its next bot. Wolverine hands
      // out such messages once they are this old; its default is an hour. The look for them runs every 10 s (below) whatever
      // the age, so a shorter one adds no query. A message a server does hold, waiting or running, is not taken for lost: its
      // age starts again every third of this time, one small update when a message is held that long (the bot dealer's
      // 15 s wait). Should one be handed out twice all the same, both runs reload the table, and a turn is played once.
      opts.Durability.InboxStaleTime = TimeSpan.FromSeconds(30);

      // Three looks for stored messages, each every 5 s by default. The first finds scheduled messages that are due (Hoss
      // schedules none), lost ones (above) and those no server holds; the others release what a stopped server left.
      // None is on the way of a message in normal play: that one is queued in memory as its change commits.
      opts.Durability.ScheduledJobPollingTime = StoredMessagesPoll;
      opts.Durability.NodeReassignmentPollingTime = StoppedServersPoll;
      opts.Durability.OrphanedMessageSweepPollingTime = StoppedServersPoll;

      // The bot driver waits out the bot's thinking time on its own queue, so a waiting bot neither holds
      // up the realtime push nor another game's bots (docs/decisions/0003-bots.md).
      opts.LocalQueue(BotDriverHandler.Queue).MaximumParallelMessages(64);
    });

    // A game message whose tries ran out while the host keeps running: its game is sent its change again once the database answers.
    services.AddSingleton(sp => LostGameMessages.For(sp));
    services.AddSingleton<IDeadLetterInterceptor, GivenUpGameMessages>();
    // #92: on start, every game whose turn is a bot's gets that bot's turn again, so no table waits for good.
    services.AddHostedService<BotRecovery>();

    return services;
  }
}
