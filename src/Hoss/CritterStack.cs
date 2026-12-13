using Hoss.Domain;
using Hoss.Features.Bots;
using Hoss.Features.DealHand;
using Hoss.Features.FeedbackInbox;
using Hoss.Telemetry;
using JasperFx.Events;
using JasperFx.Events.Projections;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Polecat;
using Wolverine;
using Wolverine.Polecat;

namespace Hoss;

public static class CritterStack
{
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
        opts.Projections.Snapshot<FeedbackNote>(SnapshotLifecycle.Inline);
        opts.Schema.For<FeedbackNote>().Index(n => n.SubmittedAt);
      })
      // Polecat does NOT create pc_streams/pc_events lazily on FetchForWriting (unlike Marten), so a
      // [WriteAggregate] on a fresh database fails with "Invalid object name". Build everything at startup.
      .ApplyAllDatabaseChangesOnStartup()
      .IntegrateWithWolverine();

    // One log line per game milestone, after the commit, whoever appended (docs/telemetry.md).
    services.ConfigurePolecat((sp, opts) => opts.Listeners.Add(new GameMilestones(sp.GetRequiredService<ILogger<GameMilestones>>())));

    // GameChangedHandler pushes through IHubContext<GameHub>; the host maps the hub at /hubs/game.
    services.AddSignalR();

    services.AddSingleton(new Shuffler(Random.Shared));   // the deal's randomness, method-injected into DealHand

    // Bots: how long a bot waits before it moves (the "Bots" section; docs/decisions/0003-bots.md).
    services.AddOptions<BotSettings>().BindConfiguration(BotSettings.Section);

    // The feedback inbox's key (Feedback:InboxKey, a Container App secret); unset keeps the inbox off.
    services.AddOptions<FeedbackInboxSettings>().BindConfiguration(FeedbackInboxSettings.Section);

    services.AddWolverine(opts =>
    {
      opts.Policies.AutoApplyTransactions();
      opts.Discovery.IncludeAssembly(typeof(CritterStack).Assembly);

      // The bot driver waits out the bot's thinking time on its own queue, so a waiting bot neither holds
      // up the realtime push nor another game's bots (docs/decisions/0003-bots.md).
      opts.LocalQueue(BotDriverHandler.Queue).MaximumParallelMessages(64);
    });

    return services;
  }
}
