using System.Net;
using Hoss.Domain;
using Hoss.WebTests.Harness;
using Hoss.WebTests.Harness.Chaos;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Chaos;

/// <summary>
/// One smoke experiment per fault seam (#90): the fault takes hold where it should, lets go when released (always in a
/// <c>using</c> or <c>finally</c>), and the steady state holds afterwards. A fail-once seam proves only that it fired
/// where it should; what the system does after such a failure (it is retried) is asserted by the full experiments in
/// <see cref="GameChangedDeliveryShould"/> (#91).
/// </summary>
[Trait("Category", "Chaos")]
public class ChaosSeamsShould(ChaosAppFixture fixture) : ChaosExperiment(fixture)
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

    await TrackAsync(() => bob.ReadyAsync());

    Pushes.FailuresFor(gameId).Should().Be(1);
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

  /// <summary>
  /// #294: the previous experiment's teardown can end with a bot turn still waiting at its gate (ExploreShould's
  /// StopBotsAsync leaves it there when it had not arrived yet). The next experiment's reset lets that turn go when it
  /// clears the bot gates, just before Polecat's ResetAllData deletes the snapshots and then the events. A turn that
  /// commits in between stores a snapshot built without the game's GameCreated, with null players, and the GameChanged
  /// handlers that reload it fail with ArgumentNullException until they are dead-lettered, which fails whichever
  /// experiment checks the dead letters next. A turn that commits after the events are gone fails with
  /// EventStreamUnexpectedMaxEventIdException instead and is discarded. Either way the turn of the previous experiment
  /// still tried to commit, which Commits counts. The reset drops such a turn and lets the turns already playing finish
  /// first.
  /// </summary>
  [Fact]
  public async Task Leave_nothing_of_a_bot_turn_waiting_at_its_gate_when_the_next_experiment_resets()
  {
    var (gameId, ann) = await BotTableAsync();
    var gate = Bots.Hold(gameId);
    await ann.ReadyAsync();
    await gate.Reached;
    (await LedgerAsync(gameId)).Count<V1.HandDealt>().Should().Be(0, "the bot's deal waits at the gate");

    // The turn is still waiting at its gate: the reset itself lets it go (Bots.Clear), as seed 40016's reset did after
    // seed 40012.
    await Fixture.ResetAsync();

    // A turn the reset let go plays and tries to commit; when that commit fails, Wolverine logs the failure on the
    // BotTurn chain. A turn the reset dropped never gets there and logs nothing, so this wait runs out its patience.
    await Fixture.Logs.WaitForAsync(
      e => e.Category == typeof(Hoss.Features.Bots.BotTurn).FullName && e.Level >= Microsoft.Extensions.Logging.LogLevel.Warning, ChaosHold.Patience);

    await using var session = Store.QuerySession();
    var snapshots = await session.AdvancedSql.QueryAsync<string>("select data from hoss.pc_doc_hossgame", default);
    Commits.AttemptsFor(gameId).Should().Be(0, "the reset drops a bot turn waiting at its gate instead of letting it play");
    snapshots.Should().BeEmpty("the reset deleted every game, and no turn of the previous experiment wrote one back");
    (await SteadyState.DeadLettersAsync(Host)).Should().BeEmpty("no message of the previous experiment fails after the reset");
    Fixture.Logs.All.Should().NotContain(e => e.Properties.Values.Any(v => v != null && v.ToString()!.Contains("ArgumentNullException")),
      "no GameChanged handler reloads a snapshot without players");
  }

  [Fact]
  public async Task Fail_a_bot_turn_once()
  {
    var (gameId, ann) = await BotTableAsync();
    Bots.Fail(gameId);

    await TrackAsync(() => ann.ReadyAsync());

    Bots.FailuresFor(gameId).Should().Be(1);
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
  public async Task Hold_all_concurrent_commits_and_abort_them_together_when_failed()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    var before = await LedgerAsync(gameId);
    var held = Commits.HoldAll(gameId);
    Task both;
    try
    {
      both = Task.WhenAll(ann.ReadyAsync(), bob.ReadyAsync());
      await held.Reached;
      var deadline = DateTime.UtcNow + ChaosHold.Patience;
      while (Commits.AttemptsFor(gameId) < 2 && DateTime.UtcNow < deadline)
        await Task.Delay(10);
      Commits.AttemptsFor(gameId).Should().BeGreaterThanOrEqualTo(2, "both concurrent commits reached the barrier");
      SteadyState.NothingAppended(before, await LedgerAsync(gameId));

      held.Fail(new ChaosDatabaseException($"Injected: host killed while the commit to game {gameId} waited"));
      await both;
    }
    finally
    {
      Commits.ReleaseAll(gameId, held);
      held.Release();
    }

    SteadyState.NothingAppended(before, await LedgerAsync(gameId));
    await bob.ReadyAsync();
    (await LedgerAsync(gameId)).Count<V1.PlayerReady>().Should().Be(1);
    await AssertSteadyStateAsync(gameId, [ann, bob], injectedServerErrors: 2);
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

    await TrackAsync(() => bob.ReadyAsync());

    Loads.FailuresFor(gameId, ChaosChain.Push).Should().Be(1);
    await ConvergeAsync(gameId, ann, bob);
  }

  [Fact]
  public async Task Fail_the_bot_driver_load_once()
  {
    var (gameId, ann) = await BotTableAsync();
    Loads.Fail(gameId, ChaosChain.BotDriver);

    await TrackAsync(() => ann.ReadyAsync());

    Loads.FailuresFor(gameId, ChaosChain.BotDriver).Should().Be(1);
  }

  [Fact]
  public async Task Fail_the_bot_turn_load_once()
  {
    var (gameId, ann) = await BotTableAsync();
    Loads.Fail(gameId, ChaosChain.BotTurn);

    await TrackAsync(() => ann.ReadyAsync());

    Loads.FailuresFor(gameId, ChaosChain.BotTurn).Should().Be(1);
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

    await bob.ReadyAsync();

    bob.Http.Exchanges.Single(e => e.Request.EndsWith("/ready")).Status.Should().Be((HttpStatusCode)0, "the response never reached Bob");
    (await LedgerAsync(gameId)).Count<V1.PlayerReady>().Should().Be(1, "the server did the work");
    await bob.RefreshAsync();
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }
}
