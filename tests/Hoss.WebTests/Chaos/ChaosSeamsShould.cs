using System.Net;
using Hoss.Domain;
using Hoss.WebTests.Harness;
using Hoss.WebTests.Harness.Chaos;
using Xunit.Abstractions;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Chaos;

/// <summary>
/// One smoke experiment per fault seam (#90): the fault takes hold where it should, lets go when released (always in a
/// <c>using</c> or <c>finally</c>), and the steady state holds afterwards. A fail-once seam proves only that it fired
/// where it should: what the system does after such a failure (retried, or lost) is the question of the scenario issues
/// (#91, #92), so those outcomes are written to the test output, not asserted here.
/// </summary>
[Trait("Category", "Chaos")]
public class ChaosSeamsShould(ChaosAppFixture fixture, ITestOutputHelper output) : ChaosExperiment(fixture)
{
  // --- ChaosHubContext: the push on the wire ---

  [Fact]
  public async Task Hold_a_push_on_the_wire_until_it_is_released()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    long committed;
    using (var held = Pushes.Hold(gameId))
    {
      await bob.ReadyAsync();
      await held.Reached;
      committed = (await ReadServerAsync(gameId)).Version;
      ann.Session.Game!.Version.Should().BeLessThan(committed, "Ann hears of Bob's ready only through the held push");
    }

    await AssertSteadyStateAsync(gameId, [ann, bob]);
    Pushes.SentFor(gameId).Should().Contain(committed);
  }

  [Fact]
  public async Task Send_every_push_twice()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    var heard = ann.PushesReceived;
    Pushes.Duplicate(gameId);

    await TrackAsync(() => bob.ReadyAsync());

    var version = (await ReadServerAsync(gameId)).Version;
    Pushes.SentFor(gameId).TakeLast(2).Should().Equal(version, version);
    await ann.WaitForPushesAsync(heard + 2);
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  [Fact]
  public async Task Fail_a_push_once()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    Pushes.Fail(gameId);

    var tracked = await TrackAsync(() => bob.ReadyAsync());

    Pushes.FailuresFor(gameId).Should().Be(1);
    tracked.AllExceptions().Should().ContainSingle().Which.Should().BeOfType<Microsoft.AspNetCore.SignalR.HubException>();
    output.WriteLine($"After one failed push: sent {string.Join(",", Pushes.SentFor(gameId))}, " +
      $"dead letters [{string.Join("; ", await SteadyState.DeadLettersAsync(Host))}]");

    await TrackAsync(() => ann.ReadyAsync());   // the next push goes through
    await ConvergeAsync(gameId, ann, bob);
  }

  // --- ChaosNotificationGates: GameChanged per handler chain, before the snapshot is read ---

  [Fact]
  public async Task Hold_the_push_chain_and_the_bot_driver_chain_separately()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    using var push = Notifications.Hold(gameId, ChaosChain.Push);
    using var driver = Notifications.Hold(gameId, ChaosChain.BotDriver);

    await bob.ReadyAsync();

    await Task.WhenAll(push.Reached, driver.Reached);   // one GameChanged, an envelope per handler, each held on its own
    driver.Release();
    push.Release();
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  [Fact]
  public async Task Hold_a_push_before_it_reads_the_snapshot()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    long first, second;
    using (var held = Notifications.Hold(gameId, ChaosChain.Push))
    {
      await bob.ReadyAsync();
      await held.Reached;
      first = (await ReadServerAsync(gameId)).Version;
      await TrackAsync(() => ann.ReadyAsync());   // overtakes the held push
      second = (await ReadServerAsync(gameId)).Version;
    }

    await ann.WaitForPushesAsync(1);
    await AssertSteadyStateAsync(gameId, [ann, bob]);
    Pushes.SentFor(gameId).Should().NotContain(first, "the held push reads the snapshot once released, so it carries the later version")
      .And.Contain(second);
  }

  [Fact]
  public async Task Hold_the_bot_driver_until_released()
  {
    var (gameId, ann) = await BotTableAsync();
    long ready;
    using (var held = Notifications.Hold(gameId, ChaosChain.BotDriver))
    {
      await ann.ReadyAsync();
      await held.Reached;
      var server = await ReadServerAsync(gameId);
      (server.Stage, server.CurrentSeat).Should().Be((GameStage.ReadyToDeal, 1), "the bot on seat 1 deals next");
      Bots.StartedFor(gameId).Should().Be(0, "no bot turn is sent while the driver is held");
      ready = server.Version;
    }

    await SteadyState.BotMovesAsync(() => ReadServerAsync(gameId), Pushes, [ann], ready);
    await AssertSteadyStateAsync(gameId, [ann]);
  }

  // --- ChaosBotGates: BotTurn before BotTurnHandler ---

  [Fact]
  public async Task Hold_a_bot_turn_until_released()
  {
    var (gameId, ann) = await BotTableAsync();
    long ready;
    using (var held = Bots.Hold(gameId))
    {
      await ann.ReadyAsync();
      await held.Reached;
      ready = (await ReadServerAsync(gameId)).Version;
      (await LedgerAsync(gameId)).Count<V1.HandDealt>().Should().Be(0, "the bot's deal waits at the gate");
    }

    await SteadyState.BotMovesAsync(() => ReadServerAsync(gameId), Pushes, [ann], ready);
    await AssertSteadyStateAsync(gameId, [ann]);
  }

  [Fact]
  public async Task Fail_a_bot_turn_once()
  {
    var (gameId, ann) = await BotTableAsync();
    Bots.Fail(gameId);

    var tracked = await TrackAsync(() => ann.ReadyAsync());

    Bots.FailuresFor(gameId).Should().Be(1);
    tracked.AllExceptions().Should().Contain(e => e is ChaosDatabaseException);
    var ledger = await LedgerAsync(gameId);
    output.WriteLine($"After one failed bot turn: bot turns started {Bots.StartedFor(gameId)}, dealt {ledger.Count<V1.HandDealt>()}, " +
      $"ledger v{ledger.Version}, dead letters [{string.Join("; ", await SteadyState.DeadLettersAsync(Host))}]");
  }

  // --- ChaosCommitFaults: the commit to a game's stream ---

  [Fact]
  public async Task Hold_a_commit_without_holding_other_games()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    var before = await LedgerAsync(gameId);
    Task ready;
    using (var held = Commits.Hold(gameId))
    {
      ready = bob.ReadyAsync();
      await held.Reached;
      SteadyState.NothingAppended(before, await LedgerAsync(gameId));
      var other = await Host.CreateGameAsync();
      await Host.JoinAsync(other, "Cid", Team.NorthSouth);   // another game commits meanwhile
    }

    await ready;
    (await LedgerAsync(gameId)).Count<V1.PlayerReady>().Should().Be(1);
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  [Fact]
  public async Task Fail_a_commit_once_with_a_database_error()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    var before = await LedgerAsync(gameId);
    Commits.FailWithDatabaseError(gameId);

    await bob.ReadyAsync();

    Commits.FailuresFor(gameId).Should().Be(1);
    bob.Http.Exchanges.Last(e => e.Request.EndsWith("/ready")).Status.Should().Be(HttpStatusCode.ServiceUnavailable);   // #96
    bob.Session.Error.Should().Be("The game server is busy. Try again in a moment.");
    SteadyState.NothingAppended(before, await LedgerAsync(gameId));

    await bob.ReadyAsync();   // the player taps again
    (await LedgerAsync(gameId)).Count<V1.PlayerReady>().Should().Be(1);
    await AssertSteadyStateAsync(gameId, [ann, bob], injectedServerErrors: 1);
  }

  [Fact]
  public async Task Fail_a_commit_once_with_a_concurrency_conflict()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    Commits.FailWithConcurrencyConflict(gameId);

    await bob.ReadyAsync();

    bob.Http.Exchanges.Where(e => e.Request.EndsWith("/ready")).Select(e => e.Status)
      .Should().Equal([HttpStatusCode.Conflict, HttpStatusCode.OK], "a 409 is re-read and sent once more by GameSession");
    bob.Session.Error.Should().BeNull();
    Commits.AttemptsFor(gameId).Should().BeGreaterThanOrEqualTo(2);
    (await LedgerAsync(gameId)).Count<V1.PlayerReady>().Should().Be(1);
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  // --- ChaosLoadFaults: a handler's read of the game ---

  [Fact]
  public async Task Fail_the_push_chain_load_once()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    Loads.Fail(gameId, ChaosChain.Push);

    var tracked = await TrackAsync(() => bob.ReadyAsync());

    Loads.FailuresFor(gameId, ChaosChain.Push).Should().Be(1);
    tracked.AllExceptions().Should().ContainSingle().Which.Should().BeOfType<ChaosDatabaseException>();
    output.WriteLine($"After one failed push-chain load: sent {string.Join(",", Pushes.SentFor(gameId))}, " +
      $"dead letters [{string.Join("; ", await SteadyState.DeadLettersAsync(Host))}]");

    await TrackAsync(() => ann.ReadyAsync());   // the next push loads and goes through
    await ConvergeAsync(gameId, ann, bob);
  }

  [Fact]
  public async Task Fail_the_bot_driver_load_once()
  {
    var (gameId, ann) = await BotTableAsync();
    Loads.Fail(gameId, ChaosChain.BotDriver);

    var tracked = await TrackAsync(() => ann.ReadyAsync());

    Loads.FailuresFor(gameId, ChaosChain.BotDriver).Should().Be(1);
    tracked.AllExceptions().Should().Contain(e => e is ChaosDatabaseException);
    var ledger = await LedgerAsync(gameId);
    output.WriteLine($"After one failed bot-driver load: bot turns started {Bots.StartedFor(gameId)}, dealt {ledger.Count<V1.HandDealt>()}, " +
      $"dead letters [{string.Join("; ", await SteadyState.DeadLettersAsync(Host))}]");
  }

  [Fact]
  public async Task Fail_the_bot_turn_load_once()
  {
    var (gameId, ann) = await BotTableAsync();
    Loads.Fail(gameId, ChaosChain.BotTurn);

    var tracked = await TrackAsync(() => ann.ReadyAsync());

    Loads.FailuresFor(gameId, ChaosChain.BotTurn).Should().Be(1);
    tracked.AllExceptions().Should().Contain(e => e is ChaosDatabaseException);
    var ledger = await LedgerAsync(gameId);
    output.WriteLine($"After one failed bot-turn load: bot turns started {Bots.StartedFor(gameId)}, dealt {ledger.Count<V1.HandDealt>()}, " +
      $"dead letters [{string.Join("; ", await SteadyState.DeadLettersAsync(Host))}]");
  }

  // --- ClientHttpFaults: one player's response after the server answered ---

  [Fact]
  public async Task Hold_a_response_after_the_server_answered()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    Task ready;
    using (var held = bob.Http.HoldResponse(ClientHttpFaults.Command("ready")))
    {
      ready = bob.ReadyAsync();
      await held.Reached;
      (await LedgerAsync(gameId)).Count<V1.PlayerReady>().Should().Be(1, "the server committed before the response was held");
      await ConvergeAsync(gameId, ann);   // Ann hears of it through the push
      ready.IsCompleted.Should().BeFalse("Bob's own call still waits for its answer (his push may already have shown it)");
    }

    await ready;
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  [Fact]
  public async Task Lose_a_response_after_the_server_answered()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    bob.Http.LoseResponse(ClientHttpFaults.Command("ready"));

    var lost = () => bob.ReadyAsync();

    await lost.Should().ThrowAsync<HttpRequestException>("GameSession does not catch a dropped connection on a command");
    (await LedgerAsync(gameId)).Count<V1.PlayerReady>().Should().Be(1, "the server did the work");
    await bob.RefreshAsync();
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }
}
