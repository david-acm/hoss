using System.Diagnostics;
using System.Net;
using Hoss.Domain;
using Hoss.WebTests.Harness;
using Hoss.WebTests.Harness.Chaos;
using Xunit.Abstractions;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Chaos;

/// <summary>
/// Database faults and the cold start (#96). Dev runs on an Azure SQL serverless database that auto-pauses, and an
/// app that scales to zero, as production once did (infra/env/dev.bicepparam): the first players after an idle hour meet a database that is
/// resuming, and they tend to arrive together. In process, the commit and read seams stand in for a slow or failing SQL
/// Server; at container level, <c>docker pause</c> on the SQL Server container stands in for the paused database.
/// </summary>
[Trait("Category", "Chaos")]
public class DatabaseFaultsShould(ChaosAppFixture fixture, ITestOutputHelper output) : ChaosExperiment(fixture)
{
  /// <summary>How long the database stays paused: inside the 30 s command timeout, past the 15 s test connect timeout.</summary>
  private static readonly TimeSpan PauseLength = TimeSpan.FromSeconds(20);

  /// <summary>How long a request may take while the database resumes before the experiment calls it stuck.</summary>
  private static readonly TimeSpan Recovery = TimeSpan.FromSeconds(90);

  // --- 1. A held commit (SQL Server slow or locked on one game) ---

  [Fact]
  public async Task Stall_only_the_game_whose_commit_is_held_and_converge_once_it_is_released()
  {
    var (held, ann, bob) = await LobbyAsync();
    var (other, cid, dee) = await LobbyAsync();
    var before = await LedgerAsync(held);
    Task ready;
    using (var hold = Commits.Hold(held))
    {
      ready = bob.ReadyAsync();
      await hold.Reached;

      await cid.ReadyAsync();   // the other table carries on meanwhile, pushes included
      await dee.ReadyAsync();
      await ConvergeAsync(other, cid, dee);
      (await LedgerAsync(other)).Count<V1.PlayerReady>().Should().Be(2);

      SteadyState.NothingAppended(before, await LedgerAsync(held));
      ready.IsCompleted.Should().BeFalse("Bob's ready waits on its commit");
      ann.Session.Game!.Version.Should().Be(before.Version, "nothing was pushed for the held game");
    }

    await ready;
    (await LedgerAsync(held)).Count<V1.PlayerReady>().Should().Be(1);
    await AssertSteadyStateAsync(held, [ann, bob]);
    await AssertSteadyStateAsync(other, [cid, dee]);
  }

  // --- 2. A failed commit (SQL Server unreachable when the command commits) ---

  [Fact]
  public async Task Fail_a_commit_with_a_database_error_as_service_unavailable_and_land_the_retry_once()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    var before = await LedgerAsync(gameId);
    var pushed = Pushes.SentFor(gameId).Count;
    Commits.FailWithDatabaseError(gameId);

    await TrackAsync(() => bob.ReadyAsync());

    Commits.FailuresFor(gameId).Should().Be(1);
    SteadyState.NothingAppended(before, await LedgerAsync(gameId));
    Pushes.SentFor(gameId).Should().HaveCount(pushed, "a command that wrote nothing announces nothing");
    bob.Http.Exchanges.Last(e => e.Request.EndsWith("/ready")).Status.Should().Be(HttpStatusCode.ServiceUnavailable,
      "a database fault is the server's temporary trouble, not a bug: 503, safe to try again");
    bob.Session.Error.Should().Be("The game server is busy. Try again in a moment.");
    bob.Session.Game!.Version.Should().Be(before.Version, "the table stays as it was");

    await bob.ReadyAsync();   // the player taps again, from the same page

    bob.Session.Error.Should().BeNull();
    (await LedgerAsync(gameId)).Count<V1.PlayerReady>().Should().Be(1, "the retry lands once");
    await AssertSteadyStateAsync(gameId, [ann, bob], injectedServerErrors: 1);
  }

  // --- 2b. A commit that landed but whose answer was lost (the connection drops as SQL Server commits) ---
  // The events are stored, and so are the messages that tell the table and drive the next bot, but the server that wrote
  // them was told the save failed and never queued them. Nobody plays again here: the server has to find them by itself.

  /// <summary>How long a table may wait for the messages of a save that looked failed (docs/decisions/0003-bots.md).</summary>
  private static readonly TimeSpan LostAnswer = TimeSpan.FromSeconds(60);

  [Fact]
  public async Task Move_the_next_bot_when_a_bots_move_was_saved_but_looked_failed()
  {
    var (gameId, ann) = await BotTableAsync();
    using (var driver = Notifications.Hold(gameId, ChaosChain.BotDriver))
    {
      await ann.ReadyAsync();
      await driver.Reached;
      Commits.LoseTheAnswer(gameId);   // the next commit is the bot's deal
    }

    await SteadyState.BotMovesAsync(() => ReadServerAsync(gameId), Pushes, [], ann.Session.Game!.Version);
    await Bots.WaitUntilIdleAsync(ChaosHold.Patience);
    Commits.LostAnswersFor(gameId).Should().Be(1);
    var dealt = await LedgerAsync(gameId);
    dealt.Deals(hand: 1).Should().Be(1, "the deal was saved");

    var clock = Stopwatch.StartNew();
    await SteadyState.BotMovesAsync(() => ReadServerAsync(gameId), Pushes, [], dealt.Version, LostAnswer);

    output.WriteLine($"The next bot moved {clock.Elapsed.TotalSeconds:0.0}s after the deal that looked failed");
    await AssertSteadyStateAsync(gameId, [ann]);
    (await LedgerAsync(gameId)).Deals(hand: 1).Should().Be(1, "the retry of the turn dealt nothing");
  }

  [Fact]
  public async Task Move_the_bot_when_a_persons_move_was_saved_but_looked_failed()
  {
    var (gameId, ann) = await BotTableAsync();
    Commits.LoseTheAnswer(gameId);

    await ann.ReadyAsync();

    ann.Http.Exchanges.Last(e => e.Request.EndsWith("/ready")).Status.Should().Be(HttpStatusCode.ServiceUnavailable);
    Commits.LostAnswersFor(gameId).Should().Be(1);
    var ready = await LedgerAsync(gameId);
    ready.Events[^1].Data.Should().BeOfType<V1.PlayerReady>("her ready was saved, whatever she was told");

    var clock = Stopwatch.StartNew();
    await SteadyState.BotMovesAsync(() => ReadServerAsync(gameId), Pushes, [], ready.Version, LostAnswer);

    output.WriteLine($"The bot moved {clock.Elapsed.TotalSeconds:0.0}s after the ready that looked failed");
    await AssertSteadyStateAsync(gameId, [ann], injectedServerErrors: 1);
  }

  // --- 3. A transient failure on GET /api/games/{id} during a refresh ---

  [Theory]
  [InlineData(false)]
  [InlineData(true)]   // #405: with the push's view applied where safe, the error still clears on the next push
  public async Task Keep_the_last_good_view_when_a_refresh_fails_and_recover_on_the_next_push(bool applyPushes)
  {
    var (gameId, ann, bob) = await LobbyAsync(applyPushes);
    var shown = ann.Session.Game!.Version;
    var heard = ann.PushesReceived;
    using (var push = Pushes.Hold(gameId))
    {
      await bob.ReadyAsync();   // Bob's own refresh reads before the fault is armed
      await push.Reached;
      Loads.FailRead(gameId, ann.PlayerId!.Value);
    }

    await ann.WaitForPushesAsync(heard + 1);   // her refresh after the push is the read that fails
    await WaitForFailedReadAsync(ann, gameId);   // the push only starts that refresh: wait for its answer
    Loads.ReadFailuresFor(gameId, ann.PlayerId!.Value).Should().Be(1);
    ann.Session.Game!.Version.Should().Be(shown, "a failed read leaves the table she had");
    output.WriteLine($"Ann's page after the failed refresh: error \"{ann.Session.Error}\"");

    await TrackAsync(() => bob.AddBotAsync(Team.NorthSouth, BotLevel.Easy));   // the next push, from someone else
    await AssertSteadyStateAsync(gameId, [ann, bob], injectedServerErrors: 1);
    ann.Session.Error.Should().BeNull("her page read the table again, so the failed read's error is gone");
  }

  /// <summary>
  /// Waits, on the player's own session changes, until the read <see cref="ChaosLoadFaults.FailRead"/> armed has
  /// failed: the server counts it before the player sees the error, so the count is settled once she has.
  /// </summary>
  private async Task WaitForFailedReadAsync(ChaosPlayer player, int gameId)
  {
    using var window = new CancellationTokenSource(SteadyState.ConvergenceWindow);
    while (true)
    {
      var changed = player.NextChangeAsync(window.Token);
      if (Loads.ReadFailuresFor(gameId, player.PlayerId!.Value) > 0)
        return;
      try
      {
        await changed;
      }
      catch (OperationCanceledException) when (window.IsCancellationRequested)
      {
        return;   // the assertion that follows says what was missing
      }
    }
  }

  // --- 4. The database paused while four players join and ready up together ---

  [Fact]
  public async Task Land_every_join_and_ready_once_when_the_database_resumes()
  {
    var players = new[] { Player("Ann"), Player("Bob"), Player("Cid"), Player("Dee") };
    var gameId = await players[0].CreateGameAsync();
    foreach (var player in players.Skip(1))
      await player.OpenAsync(gameId);

    Task[] arriving;
    var clock = Stopwatch.StartNew();
    await Fixture.PauseDatabaseAsync();
    try
    {
      arriving = [.. players.Select((p, i) => JoinAndReadyAsync(p, i % 2 == 0 ? Team.NorthSouth : Team.EastWest))];
      await Task.Delay(PauseLength);   // the outage itself: the database is paused this long
    }
    finally
    {
      await Fixture.UnpauseDatabaseAsync();
    }

    await Task.WhenAll(arriving).WaitAsync(Recovery);
    output.WriteLine($"All four joined and ready {clock.Elapsed.TotalSeconds:0.0}s after the pause began");
    output.WriteLine(string.Join(Environment.NewLine, Fixture.Responses.All.Select(e => $"{e.Status:D} {e.Request}")));

    var ledger = await LedgerAsync(gameId);
    ledger.Count<V2.PlayerJoinedV2>().Should().Be(4, "every join lands once");
    ledger.Count<V1.PlayerReady>().Should().Be(4, "every ready lands once, sent with the seat's token");
    players.Select(p => p.Session.Error).Should().AllSatisfy(e => e.Should().BeNull());
    (await ReadServerAsync(gameId)).Stage.Should().Be(GameStage.ReadyToDeal);
    await AssertSteadyStateAsync(gameId, players);
  }

  [Fact]
  public async Task Let_a_bot_table_play_on_once_the_database_resumes()
  {
    var (gameId, ann) = await BotTableAsync();
    var before = (await ReadServerAsync(gameId)).Version;

    Task ready;
    await Fixture.PauseDatabaseAsync();
    try
    {
      ready = ann.ReadyAsync();   // makes the bot on seat 1 the dealer
      await Task.Delay(PauseLength);
    }
    finally
    {
      await Fixture.UnpauseDatabaseAsync();
    }

    await ready.WaitAsync(Recovery);
    ann.Session.Error.Should().BeNull();
    (await LedgerAsync(gameId)).Count<V1.PlayerReady>().Should().Be(1);
    await SteadyState.BotMovesAsync(() => ReadServerAsync(gameId), Pushes, [ann], before + 1);
    (await LedgerAsync(gameId)).Deals(hand: 1).Should().Be(1, "the bot dealer dealt once the database was back");
    await AssertSteadyStateAsync(gameId, [ann]);
  }

  // --- The probes while the database is paused ---

  [Fact]
  public async Task Answer_live_throughout_and_ready_only_while_the_database_answers()
  {
    using var http = Host.Server.CreateClient();
    (await http.GetAsync("/health/ready")).StatusCode.Should().Be(HttpStatusCode.OK);

    await Fixture.PauseDatabaseAsync();
    try
    {
      var live = Stopwatch.StartNew();
      (await http.GetAsync("/health/live")).StatusCode.Should().Be(HttpStatusCode.OK, "liveness never touches the database");
      live.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1));
      var ready = Stopwatch.StartNew();
      var answer = await Probe(http, "/health/ready");
      output.WriteLine($"/health/ready answered {(answer is null ? "nothing" : $"{answer:D}")} after {ready.Elapsed.TotalSeconds:0.0}s with the database paused");
      answer.Should().Be(HttpStatusCode.ServiceUnavailable,
        "readiness says unhealthy within its 8 s check timeout, inside the Container App probe's 10 s, while the database does not answer");
      (await http.GetAsync("/health/live")).StatusCode.Should().Be(HttpStatusCode.OK);
    }
    finally
    {
      await Fixture.UnpauseDatabaseAsync();
    }

    var back = Stopwatch.StartNew();
    while (await Probe(http, "/health/ready") != HttpStatusCode.OK)
      back.Elapsed.Should().BeLessThan(Recovery, "readiness comes back once the database answers, without a restart");
    output.WriteLine($"Ready again {back.Elapsed.TotalSeconds:0.0}s after the database resumed");
  }

  /// <summary>Longer than the readiness check's 8 s timeout, shorter than anything a paused database would take.</summary>
  private static readonly TimeSpan ProbePatience = TimeSpan.FromSeconds(12);

  private static async Task<HttpStatusCode?> Probe(HttpClient http, string path)
  {
    // On its own thread and bounded: the in-memory server runs a request on the caller's thread until it first yields,
    // and a probe that blocks there must fail the experiment, not hang it (as the platform's probe gives up after 10 s).
    try
    {
      return (await Task.Run(() => http.GetAsync(path)).WaitAsync(ProbePatience)).StatusCode;
    }
    catch (TimeoutException)
    {
      return null;
    }
  }

  // --- 5. A cold start: the app scales from zero onto a paused database, and a group arrives at once ---

  [Fact]
  public async Task Start_from_zero_on_a_paused_database_while_a_group_creates_and_joins()
  {
    await Fixture.ScaleToZeroAsync();   // the app went first; the database paused after it
    await Fixture.PauseDatabaseAsync();
    var clock = Stopwatch.StartNew();
    Task<Alba.IAlbaHost> starting;
    Task<int> created;
    Task[] joining;
    var ann = Player("Ann");
    var others = new[] { Player("Bob"), Player("Cid"), Player("Dee") };
    try
    {
      starting = Fixture.StartFromZero();
      created = Task.Run(() => ann.CreateGameAsync());   // the first request, held until the host is up
      joining = [.. others.Select(p => Task.Run(async () =>
      {
        var gameId = await created;
        await p.OpenAsync(gameId);
        await p.SitDownAsync(p.Name is "Cid" ? Team.NorthSouth : Team.EastWest);
        await p.ReadyAsync();
      }))];
      await Task.Delay(PauseLength);
    }
    finally
    {
      await Fixture.UnpauseDatabaseAsync();
    }

    await starting.WaitAsync(Recovery);
    output.WriteLine($"Host started {clock.Elapsed.TotalSeconds:0.0}s after the cold start began");
    var gameId = await created.WaitAsync(Recovery);
    await ann.SitDownAsync(Team.NorthSouth);
    await ann.ReadyAsync();
    await Task.WhenAll(joining).WaitAsync(Recovery);
    output.WriteLine($"Everyone seated and ready {clock.Elapsed.TotalSeconds:0.0}s after the cold start began");
    output.WriteLine(string.Join(Environment.NewLine, Fixture.Responses.All.Select(e => $"{e.Status:D} {e.Request}")));

    var ledger = await LedgerAsync(gameId);
    ledger.Count<V2.PlayerJoinedV2>().Should().Be(4);
    ledger.Count<V1.PlayerReady>().Should().Be(4);
    await AssertSteadyStateAsync(gameId, [ann, .. others]);
  }

  private static async Task JoinAndReadyAsync(ChaosPlayer player, Team team)
  {
    await player.SitDownAsync(team);
    await player.ReadyAsync();
  }
}
