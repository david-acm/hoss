using Alba;
using Hoss.Domain;
using Hoss.Features.Bots;
using Hoss.Features.GetGame;
using Hoss.WebTests.Harness;
using Hoss.WebTests.Harness.Chaos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Polecat;
using Wolverine;
using Wolverine.Tracking;
using Xunit.Abstractions;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Chaos;

/// <summary>
/// Bots under restarts, deploys and duplicate turns (#92): does a bot table ever stall? A bot moves only after a
/// <see cref="Features.GameChanged"/> reaches the bot driver, which waits the bot's thinking time on the <c>bots</c>
/// queue and sends a <see cref="BotTurn"/>. Each experiment stops that chain somewhere (a restart or kill while the
/// driver waits, a turn dead-lettered, a second instance, a full queue) and asks whether the bot still moves, with no
/// person doing anything, as soon as a bot on a running host would, and exactly once.
/// </summary>
[Trait("Category", "Chaos")]
public class BotTableStallShould(ChaosAppFixture fixture, ITestOutputHelper output) : ChaosExperiment(fixture)
{
  // --- 1, 2: the process stops while the driver waits out the bot's thinking time ---

  [Fact]
  public async Task Move_the_due_bot_after_a_restart_while_the_driver_waits()
  {
    var (gameId, ann) = await BotTableAsync();
    var ready = await BotThinkingAsync(gameId, () => ann.ReadyAsync());

    await Fixture.RestartAsync();

    await BotMovesWithNobodyAskingAsync(gameId, ready);
    await PagesReloadAsync(gameId, ann);
    await AssertSteadyStateAsync(gameId, [ann]);
  }

  [Fact]
  public async Task Move_the_due_bot_after_a_kill_while_the_driver_waits()
  {
    var (gameId, ann) = await BotTableAsync();
    var ready = await BotThinkingAsync(gameId, () => ann.ReadyAsync());

    await Fixture.KillAsync();

    await BotMovesWithNobodyAskingAsync(gameId, ready);
    await PagesReloadAsync(gameId, ann);
    await AssertSteadyStateAsync(gameId, [ann]);
  }

  // --- 2b: another game's snapshot cannot be read when the host restarts (#313) ---
  // Seed 50160 of the nightly: a game whose stored snapshot had no players (the reset race of #294 left one behind) made
  // BotTurn.Due throw inside the start's sweep, so BotRecovery threw, the host stopped (BackgroundServiceExceptionBehavior
  // is StopHost) and no bot at any table was sent its turn again. One game the sweep cannot read is that game's problem.

  [Fact]
  public async Task Move_the_due_bot_after_a_restart_when_another_game_cannot_be_read()
  {
    var (gameId, ann) = await BotTableAsync();
    var unreadable = await StoreAGameWithNoPlayersAsync();
    var ready = await BotThinkingAsync(gameId, () => ann.ReadyAsync());

    await Fixture.RestartAsync();   // returns once the new host's recovery has logged

    await BotMovesWithNobodyAskingAsync(gameId, ready);
    Fixture.Logs.For<BotRecovery>().Should().Contain(e => e.Level == LogLevel.Error
      && Equals(e.Properties.GetValueOrDefault("GameStream"), GameId.StreamKeyFor(unreadable)),
      "the game the sweep could not read is named, and the sweep goes on without it");
    Fixture.Logs.For<BotRecovery>().Should().Contain(e => Equals(e.Properties.GetValueOrDefault("BotTurns"), 1),
      "the other table's due bot was sent its turn again");
    await PagesReloadAsync(gameId, ann);
    await AssertSteadyStateAsync(gameId, [ann]);
  }

  // --- 3: scale to zero ---

  [Fact]
  public async Task Resume_a_bot_table_on_the_next_start_with_its_person_gone()
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);
    foreach (var team in new[] { Team.NorthSouth, Team.EastWest, Team.EastWest })
      await Host.AddBotAsync(gameId, ann.PlayerId, team, BotLevel.Easy);

    // Ann readies and closes the page: no circuit, no hub connection; the bot dealer is thinking when the app scales to zero.
    var ready = await BotThinkingAsync(gameId, () => ReadyAsync(Host, gameId, ann.PlayerId));
    await Fixture.RestartAsync();

    await BotMovesWithNobodyAskingAsync(gameId, ready);   // no request for the game reaches the new host

    var back = Player("Ann");
    await back.TakeSeatAsync(gameId, ann.PlayerId, ann.SeatToken);
    await AssertSteadyStateAsync(gameId, [back]);
    output.WriteLine($"Ann comes back to v{back.Session.Game!.Version} ({back.Session.Game.Stage}), her move: {back.HasLegalMove}");
    back.HasLegalMove.Should().BeTrue("the bots played on to Ann's turn while she was away");
  }

  // --- A bot turn dead-lettered (it failed on every attempt), then the next start ---

  [Fact]
  public async Task Move_a_bot_whose_turn_was_dead_lettered_after_the_next_start()
  {
    var (gameId, ann) = await BotTableAsync();
    Bots.Fail(gameId, times: 100);   // more than any retry policy tries: a database out for longer than the retries
    await TrackAsync(() => ann.ReadyAsync());
    var ready = (await DueTurnAsync(gameId)).Version;
    (await SteadyState.DeadLettersAsync(Host)).Should().ContainSingle().Which.Should().Contain(nameof(BotTurn));

    await Fixture.ScaleToZeroAsync();
    Bots.Clear();   // the database is back only now, so it is the next start that moves the bot, not the host that stopped
    await Fixture.StartFromZero();

    await BotMovesWithNobodyAskingAsync(gameId, ready);
    (await Fixture.Logs.WaitForAsync(e => e.Category == "Hoss.Features.Bots.BotRecovery" && Equals(e.Properties.GetValueOrDefault("BotTurns"), 1), ChaosHold.Patience))
      .Should().ContainSingle("the start logs one line counting the bot turns it sent again (docs/telemetry.md)");
    await PagesReloadAsync(gameId, ann);
    await ConvergeAsync(gameId, ann);
    await SteadyState.NoStuckTableAsync(() => ReadServerAsync(gameId), Pushes, [ann]);
    SteadyState.Consistent(await LedgerAsync(gameId));
    await SteadyState.FoldEqualsSnapshotAsync(Store, () => ReadServerAsync(gameId), gameId);
  }

  // --- The same, on a host that keeps running: nobody restarts it, and nobody at the table does anything ---

  [Fact]
  public async Task Move_a_bot_whose_turn_was_dead_lettered_once_the_database_is_back()
  {
    var (gameId, ann) = await BotTableAsync();
    Bots.Fail(gameId, times: 100);   // more than any retry policy tries: a database out for longer than the retries
    await TrackAsync(() => ann.ReadyAsync());
    var ready = (await DueTurnAsync(gameId)).Version;
    (await SteadyState.DeadLettersAsync(Host)).Should().ContainSingle().Which.Should().Contain(nameof(BotTurn));

    Bots.Clear();   // the database is back

    await BotMovesOnTheSameHostAsync(gameId, ann, ready);
  }

  /// <summary>
  /// A database that hangs for a few minutes: no try fails, each is cancelled once its time is up, which has a retry rule of
  /// its own (<see cref="GameMessageRetries"/> sends a cancelled try back to its queue).
  /// </summary>
  [Fact]
  public async Task Move_a_bot_whose_turn_timed_out_on_every_try_once_the_database_is_back()
  {
    var (gameId, ann) = await BotTableAsync();
    Bots.TimeOut(gameId, times: 100);
    await TrackAsync(() => ann.ReadyAsync());
    var ready = (await DueTurnAsync(gameId)).Version;
    (await SteadyState.DeadLettersAsync(Host)).Should().ContainSingle().Which.Should().Contain(nameof(BotTurn));

    Bots.Clear();   // the database is back

    await BotMovesOnTheSameHostAsync(gameId, ann, ready);
  }

  [Fact]
  public async Task Move_a_bot_whose_driver_was_dead_lettered_once_the_database_is_back()
  {
    var (gameId, ann) = await BotTableAsync();
    Loads.Fail(gameId, ChaosChain.BotDriver, times: 100);   // the driver never reads the game, so it never sends the bot's turn
    await TrackAsync(() => ann.ReadyAsync());
    var ready = (await DueTurnAsync(gameId)).Version;
    (await SteadyState.DeadLettersAsync(Host)).Should().ContainSingle().Which.Should().Contain(nameof(Features.GameChanged));

    Loads.Clear();   // the database is back

    await BotMovesOnTheSameHostAsync(gameId, ann, ready);
  }

  // --- 4: the same BotTurn delivered twice ---

  [Fact]
  public async Task Play_a_bot_turn_delivered_twice_in_a_row_once()
  {
    var (gameId, ann) = await BotTableAsync();
    using var driver = Notifications.Hold(gameId, ChaosChain.BotDriver);
    await ann.ReadyAsync();
    await driver.Reached;
    var turn = await DueTurnAsync(gameId);

    await TrackAsync(() => PublishAsync(turn));
    var afterFirst = await LedgerAsync(gameId);
    await TrackAsync(() => PublishAsync(turn));

    SteadyState.NothingAppended(afterFirst, await LedgerAsync(gameId));
    afterFirst.Events.Single(e => e.Version == turn.Version + 1).Data.Should().BeOfType<V1.HandDealt>("the first delivery dealt");
    afterFirst.Deals(hand: 1).Should().Be(1);
    driver.Release();
    await AssertSteadyStateAsync(gameId, [ann]);
  }

  [Fact]
  public async Task Play_a_bot_turn_delivered_twice_at_once_once()
  {
    var (gameId, ann) = await BotTableAsync();
    using var driver = Notifications.Hold(gameId, ChaosChain.BotDriver);
    await ann.ReadyAsync();
    await driver.Reached;
    var turn = await DueTurnAsync(gameId);

    using (var first = Bots.Hold(gameId))
    using (var second = Bots.Hold(gameId))
    {
      await PublishAsync(turn);
      await PublishAsync(turn);
      await Task.WhenAll(first.Reached, second.Reached);   // both loaded nothing yet; let them race for the stream
    }

    await SteadyState.BotMovesAsync(() => ReadServerAsync(gameId), Pushes, [ann], turn.Version);
    driver.Release();
    await AssertSteadyStateAsync(gameId, [ann]);
    var ledger = await LedgerAsync(gameId);
    ledger.Deals(hand: 1).Should().Be(1, "two deliveries of one turn deal once");
    ledger.Events.Single(e => e.Version == turn.Version + 1).Data.Should().BeOfType<V1.HandDealt>();
  }

  /// <summary>
  /// #402 (chaos seed 90035): one delivery of a turn throws once (a transient SQL error) and is retried at once, while
  /// another delivery of the same turn (in the seed, the second instance's recovery) plays the move. The retry then finds
  /// the stream past its version: a lost race, as on a first attempt, so it is dropped, not dead-lettered.
  /// </summary>
  [Fact]
  public async Task Drop_a_retried_bot_turn_that_another_delivery_played_first()
  {
    var (gameId, ann) = await BotTableAsync();
    using var driver = Notifications.Hold(gameId, ChaosChain.BotDriver);
    await ann.ReadyAsync();
    await driver.Reached;
    var turn = await DueTurnAsync(gameId);
    Bots.Fail(gameId);   // the first delivery through its gate throws, once

    using (var failing = Bots.Hold(gameId))
    using (var winning = Bots.Hold(gameId))
    using (var retry = Bots.Hold(gameId))
    {
      await PublishAsync(turn);
      await PublishAsync(turn);
      await Task.WhenAll(failing.Reached, winning.Reached);
      failing.Release();
      await retry.Reached;   // the failed delivery's retry, before it loads the stream
      Bots.FailuresFor(gameId).Should().Be(1);

      winning.Release();
      await SteadyState.BotMovesAsync(() => ReadStoreAsync(gameId), Pushes, [], turn.Version);
    }   // the retry goes on, and finds the stream past its version

    await Bots.WaitUntilIdleAsync(ChaosHold.Patience);
    driver.Release();
    await AssertSteadyStateAsync(gameId, [ann]);
    var ledger = await LedgerAsync(gameId);
    ledger.Deals(hand: 1).Should().Be(1, "the retried delivery plays nothing");
    ledger.Events.Single(e => e.Version == turn.Version + 1).Data.Should().BeOfType<V1.HandDealt>();
  }

  // --- 5: two instances on one database, a person's command on each, a bot due ---

  [Fact]
  public async Task Move_a_bot_once_when_two_instances_drive_it()
  {
    var (gameId, ann) = await BotTableAsync();
    var second = await Fixture.StartSecondInstanceAsync();
    var annThere = Player("Ann on the second instance", ann.Browser, () => second);

    // Three GameChanged, all with the bot dealer due, each held before its driver reads the snapshot: Ann's ready and
    // her return on the first instance, her leaving on the second.
    using var onReady = Notifications.Hold(gameId, ChaosChain.BotDriver);
    using var onLeave = Notifications.Hold(gameId, ChaosChain.BotDriver);
    using var onReturn = Notifications.Hold(gameId, ChaosChain.BotDriver);
    await ann.ReadyAsync();
    await onReady.Reached;
    await annThere.OpenAsync(gameId, ann.PlayerId);
    (await annThere.LeaveAsync()).Should().BeTrue();
    await onLeave.Reached;
    await ann.RefreshAsync();
    (await ann.ReturnAsync()).Should().BeTrue();
    await onReturn.Reached;
    var due = await DueTurnAsync(gameId);

    // All three drivers now read the same snapshot and send the same turn, two from one instance, one from the other.
    onReady.Release();
    onLeave.Release();
    onReturn.Release();
    await SteadyState.SettleAsync(() => ReadStoreAsync(gameId), Pushes, []);
    await ann.RefreshAsync();   // no backplane: Ann's hub hears only the first instance's pushes

    Bots.StartedFor(gameId).Should().BeGreaterThanOrEqualTo(3, "the three drivers each sent the bot's turn");
    var ledger = await LedgerAsync(gameId);
    ledger.Deals(hand: 1).Should().Be(1, "one bot move per version, whichever instance runs it");
    ledger.Events.Single(e => e.Version == due.Version + 1).Data.Should().BeOfType<V1.HandDealt>();
    await AssertSteadyStateAsync(gameId, [ann]);
    await SteadyState.NoDeadLettersAsync(second);
  }

  // --- 6: the bot deals after a scored hand (DealDelay) when the process restarts ---
  // The deal waits a day on every host (Timeout.InfiniteTimeSpan is negative, so the driver would not wait at all);
  // every other bot move is at once. So the deal can only come from the restart.

  [Fact]
  public async Task Deal_the_next_hand_after_a_restart_while_the_bot_dealer_waits()
  {
    var ann = Player("Ann");
    Fixture.BotsThink(TimeSpan.Zero, deal: TimeSpan.FromDays(1));
    var gameId = await ann.PlayWithBotsAsync(BotLevel.Easy);
    await PlayUntilAsync(gameId, ledger => ledger.Count<V1.HandScored>() >= 1, ann);
    var scored = await ReadStoreAsync(gameId);
    (scored.Stage, scored.CurrentSeat).Should().Be((GameStage.ReadyToDeal, 2), "Ann's partner bot deals the second hand");

    await Fixture.RestartAsync();

    await BotMovesWithNobodyAskingAsync(gameId, scored.Version);
    (await LedgerAsync(gameId)).Deals(hand: 2).Should().Be(1);
    await PagesReloadAsync(gameId, ann);
    await AssertSteadyStateAsync(gameId, [ann]);
  }

  // --- 7: the bot queue at capacity ---

  [Fact]
  public async Task Queue_bot_turns_beyond_the_driver_capacity_without_losing_one()
  {
    const int games = 70;   // over the bots queue's 64 parallel messages
    var think = TimeSpan.FromSeconds(1);
    var tables = new List<(int GameId, int Ann)>();
    for (var i = 0; i < games; i++)
    {
      // Ann bids first, so each table stops at her bid right after the one deal. Sitting on seat 0, she bid third: when
      // her partner bot (seat 2, first to bid) called Hoss and skipped the card ask, she sat out, the bots played the hand
      // without her, were set at the first trick and dealt the next hand (CI on #112).
      // Only a seated person adds a bot, so the bot on seat 0 (ahead of Ann) is appended straight to the store.
      var gameId = await Host.SeedGameAsync(800_000 + i, [new V1.BotSeated(new PlayerId(1), "Ada", Team.NorthSouth, new Seat(0), BotLevel.Easy)]);
      var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);    // seat 2, left of the first dealer (seat 1)
      foreach (var team in new[] { Team.EastWest, Team.EastWest })
        await Host.AddBotAsync(gameId, ann.PlayerId, team, BotLevel.Easy);
      ann.Seat.Should().Be(HossGame.FirstDealer.Next().Number, "Ann is the first to bid");
      tables.Add((gameId, ann.PlayerId));
    }

    Fixture.BotsThink(think);
    await Host.TrackActivity().Timeout(TimeSpan.FromMinutes(2)).ExecuteAndWaitAsync((IMessageContext _) =>
      Task.WhenAll(tables.Select(t => ReadyAsync(Host, t.GameId, t.Ann))));

    var waits = new List<TimeSpan>();
    foreach (var (gameId, _) in tables)
    {
      var ledger = await LedgerAsync(gameId);
      ledger.Count<V1.HandDealt>().Should().Be(1, $"game {gameId}'s bot dealer dealt");
      var readied = ledger.Events.Last(e => e.Data is V1.PlayerReady).Timestamp;
      waits.Add(ledger.Events.Single(e => e.Data is V1.HandDealt).Timestamp - readied);
    }

    waits.Sort();
    output.WriteLine($"{games} bot dealers thinking {think.TotalSeconds:0}s at once: wait to deal min {waits[0].TotalSeconds:0.00}s, " +
      $"median {waits[games / 2].TotalSeconds:0.00}s, max {waits[^1].TotalSeconds:0.00}s");
    await SteadyState.NoDeadLettersAsync(Host);
  }

  /// <summary>
  /// <paramref name="act"/> makes a bot due, and the bot driver handling it is held at its gate, before it even reads
  /// the game: the shape of a driver waiting out the bot's thinking time on the in-memory <c>bots</c> queue, without
  /// racing a real delay. Only the host stopping ends the hold (its token is cancelled). Returns the version the bot is
  /// due at.
  /// </summary>
  /// <summary>
  /// A game in play whose snapshot has no players: a stream whose first event is a deal, so the Inline snapshot is built
  /// without a <see cref="V1.GameCreated"/>, as the commit that landed in the middle of #294's reset stored it. Its code is
  /// below the range <c>CreateGame</c> draws from, so it never meets a real table.
  /// </summary>
  private async Task<int> StoreAGameWithNoPlayersAsync()
  {
    const int code = 313;
    await using (var session = Store.LightweightSession())
    {
      session.Events.StartStream<HossGame>(GameId.StreamKeyFor(code), new V1.HandDealt(1, new Seat(0), new Dictionary<Seat, IReadOnlyList<Card>>()));
      await session.SaveChangesAsync();
    }
    await using var query = Store.QuerySession();
    var stored = await query.LoadAsync<HossGame>(GameId.StreamKeyFor(code));
    stored.Should().NotBeNull();
    stored!.CurrentSeat.Should().Be(new Seat(1), "the snapshot is in play");
    stored.Players.Should().BeNull("the snapshot has no players");
    return code;
  }

  private async Task<long> BotThinkingAsync(int gameId, Func<Task> act)
  {
    var driver = Notifications.Hold(gameId, ChaosChain.BotDriver);   // released by the stop, or by the next reset
    await act();
    await driver.Reached;
    return (await DueTurnAsync(gameId)).Version;
  }

  /// <summary>
  /// The bot moves past <paramref name="version"/> within <see cref="SteadyState.ConvergenceWindow"/> of the new host
  /// starting (as quickly as a bot moves on a running host), watched from the database only: no request for the game.
  /// Writes how long it took.
  /// </summary>
  private async Task BotMovesWithNobodyAskingAsync(int gameId, long version)
  {
    var started = TimeProvider.System.GetTimestamp();
    await SteadyState.BotMovesAsync(() => ReadStoreAsync(gameId), Pushes, [], version);
    output.WriteLine($"The bot due at v{version} moved {TimeProvider.System.GetElapsedTime(started).TotalSeconds:0.0}s after the new host started");
  }

  /// <summary>
  /// The bot due at <paramref name="version"/> moves with the host still running and nobody acting, and the table plays on.
  /// The dead letter itself stays stored, so this is the steady state without <see cref="SteadyState.NoDeadLettersAsync"/>.
  /// </summary>
  private async Task BotMovesOnTheSameHostAsync(int gameId, ChaosPlayer ann, long version)
  {
    var hosts = Fixture.HostsStarted;
    var back = TimeProvider.System.GetTimestamp();
    await SteadyState.BotMovesAsync(() => ReadStoreAsync(gameId), Pushes, [], version, within: TimeSpan.FromSeconds(30));
    output.WriteLine($"The bot due at v{version} moved {TimeProvider.System.GetElapsedTime(back).TotalSeconds:0.0}s after the database was back");
    Fixture.HostsStarted.Should().Be(hosts, "no restart moved it");
    (await Fixture.Logs.WaitForAsync(e => e.Category == typeof(LostGameMessages).FullName && e.Level == LogLevel.Information
        && Equals(e.Properties.GetValueOrDefault("GameId"), gameId), ChaosHold.Patience))
      .Should().NotBeEmpty("a line says the game was sent its change again (docs/telemetry.md)");

    await SteadyState.SettleAsync(() => ReadServerAsync(gameId), Pushes, [ann]);
    await ConvergeAsync(gameId, ann);
    await SteadyState.NoStuckTableAsync(() => ReadServerAsync(gameId), Pushes, [ann]);
    var ledger = await LedgerAsync(gameId);
    SteadyState.Consistent(ledger);
    ledger.Deals(hand: 1).Should().Be(1, "the bot dealt once, however often its turn was sent");
    await SteadyState.FoldEqualsSnapshotAsync(Store, () => ReadServerAsync(gameId), gameId);
  }

  private async Task<GameResponse> ReadStoreAsync(int gameId)
  {
    await using var session = Store.QuerySession();
    var game = await session.LoadAsync<HossGame>(GameId.StreamKeyFor(gameId));
    return GameView.For(game!, viewer: null);
  }

  private async Task<BotTurn> DueTurnAsync(int gameId)
  {
    await using var session = Store.QuerySession();
    var game = await session.LoadAsync<HossGame>(GameId.StreamKeyFor(gameId));
    return BotTurn.Due(game!) ?? throw new InvalidOperationException($"No bot is due in game {gameId}.");
  }

  /// <summary>A person's ready through the API with no page open (Alba; the harness sends the seat's token).</summary>
  private static Task ReadyAsync(IAlbaHost host, int gameId, int playerId) => host.Scenario(s =>
  {
    s.Post.Url($"/api/games/{gameId}/players/{playerId}/ready");
    s.StatusCodeShouldBeOk();
  });

  private Task PublishAsync(BotTurn turn) => Host.MessageBus().PublishAsync(turn).AsTask();
}
