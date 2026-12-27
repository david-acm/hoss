using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using Hoss.Domain;
using Hoss.Telemetry;
using Hoss.WebTests.Harness;
using Hoss.WebTests.Harness.Chaos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit.Abstractions;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Chaos;

/// <summary>
/// Concurrency storms (#95): many writers on one game. A conflict is Polecat's optimistic-concurrency check on the game's
/// stream; Wolverine.HTTP answers it 409 with nothing written, and <c>GameSession</c> re-reads and sends once more. What
/// each caller sees (never a 5xx), whether the one retry recovers or gives up visibly, that nothing is written twice, and
/// that a routine conflict is not logged as an error. Counts that describe a run (the status mix, how often a second 409
/// reaches a player) are written to the test output; the steady state is asserted.
/// </summary>
[Trait("Category", "Chaos")]
public class ConcurrencyStormShould(ChaosAppFixture fixture, ITestOutputHelper output) : ChaosExperiment(fixture)
{
  private const string ConflictMessage = "Someone else moved at the same moment. Try again.";

  /// <summary>How long the no-injection storm runs.</summary>
  private static readonly TimeSpan StormFor = TimeSpan.FromSeconds(30);

  // --- 1. Injected conflicts on one seat move ---

  [Theory]
  [InlineData(1)]
  [InlineData(2)]
  [InlineData(3)]
  [InlineData(6)]
  public async Task Answer_injected_conflicts_with_409_and_retry_quietly(int conflicts)
  {
    var (gameId, ann, bob) = await LobbyAsync();
    var before = await LedgerAsync(gameId);
    Commits.FailWithConcurrencyConflict(gameId, conflicts);

    await bob.ReadyAsync();

    var statuses = ReadyStatuses(bob);
    output.WriteLine($"{conflicts} injected conflict(s), first tap: [{string.Join(", ", statuses.Select(s => (int)s))}], " +
      $"error \"{bob.Session.Error}\", {ErrorLines().Count} Error-level line(s)");
    if (conflicts <= 5)
    {
      statuses.Should().Equal([.. Enumerable.Repeat(HttpStatusCode.Conflict, conflicts), HttpStatusCode.OK],
        "GameSession re-reads and sends a collided command again, up to five times, without a word");
      bob.Session.Error.Should().BeNull();
    }
    else
    {
      statuses.Should().Equal(Enumerable.Repeat(HttpStatusCode.Conflict, 6), "GameSession sends a command at most six times");
      bob.Session.Error.Should().Be(ConflictMessage, "a conflict that outlasts the retries is shown, not swallowed");
      SteadyState.NothingAppended(before, await LedgerAsync(gameId));

      await bob.ReadyAsync();   // the player taps again, as the message asks
      bob.Session.Error.Should().BeNull();
    }

    ErrorLines().Should().BeEmpty("a routine 409 is not an error");
    (await LedgerAsync(gameId)).Count<V1.PlayerReady>().Should().Be(1, "the ready lands exactly once");
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  /// <summary>A turn is timed once it is saved (<see cref="Features.TurnTimes"/>): the try that lost the race is not a turn.</summary>
  [Fact]
  public async Task Time_a_move_that_lost_a_race_only_once_it_lands()
  {
    var table = await ChaosTable.StageAsync(Store, [], ChaosTable.CidPlaysSpades);
    var cid = Player("Cid");
    var dee = Player("Dee");
    await cid.TakeSeatAsync(table.GameId, ChaosTable.Cid.Value, table.TokenFor(ChaosTable.Cid));
    await dee.TakeSeatAsync(table.GameId, ChaosTable.Dee.Value, table.TokenFor(ChaosTable.Dee));
    (await cid.PlayAsync(Card.Parse("JS"))).Should().BeTrue();   // starts the game's turn clock: its events were staged

    var timed = new ConcurrentQueue<double>();
    using var listener = ListenForTurns("human", timed);
    Commits.FailWithConcurrencyConflict(table.GameId);

    await dee.RefreshAsync();
    (await dee.PlayAsync(Card.Parse("QS"))).Should().BeTrue();

    dee.Http.Exchanges.Where(e => e.Request.EndsWith("/cards")).Select(e => e.Status)
      .Should().Equal(HttpStatusCode.Conflict, HttpStatusCode.OK);
    timed.Should().ContainSingle();
  }

  /// <summary>A bot's too: the try whose save failed is not a turn, the retry that saved it is.</summary>
  [Fact]
  public async Task Time_a_bots_move_only_once_it_lands()
  {
    var table = await ChaosTable.StageAsync(Store, [ChaosTable.Dee], ChaosTable.CidPlaysSpades);
    var cid = Player("Cid");
    await cid.TakeSeatAsync(table.GameId, ChaosTable.Cid.Value, table.TokenFor(ChaosTable.Cid));
    var timed = new ConcurrentQueue<double>();
    using var listener = ListenForTurns("bot", timed);
    long beforeDee;
    using (var dee = Bots.Hold(table.GameId))
    {
      (await cid.PlayAsync(Card.Parse("JS"))).Should().BeTrue();   // starts the game's turn clock: its events were staged
      await dee.Reached;
      beforeDee = (await ReadServerAsync(table.GameId)).Version;
      Commits.FailWithDatabaseError(table.GameId);
    }

    await SteadyState.BotMovesAsync(() => ReadServerAsync(table.GameId), Pushes, [cid], beforeDee);
    await Bots.WaitUntilIdleAsync(ChaosHold.Patience);

    Commits.FailuresFor(table.GameId).Should().Be(1);
    timed.Should().ContainSingle();
  }

  private MeterListener ListenForTurns(string actor, ConcurrentQueue<double> timed)
  {
    var turns = Host.Services.GetRequiredService<TurnMetrics>();
    var listener = new MeterListener
    {
      InstrumentPublished = (instrument, l) => { if (ReferenceEquals(instrument.Meter.Scope, turns)) l.EnableMeasurementEvents(instrument); },
    };
    listener.SetMeasurementEventCallback<double>((_, ms, tags, _) =>
    {
      if (tags.ToArray().Contains(new("actor", actor)))
        timed.Enqueue(ms);
    });
    listener.Start();
    return listener;
  }

  // --- 2. Real races, no injection ---

  [Fact]
  public async Task Land_a_double_tap_once()
  {
    var (gameId, ann, bob) = await LobbyAsync();

    await Task.WhenAll(bob.ReadyAsync(), bob.ReadyAsync(), bob.ReadyAsync());   // one seat, three taps at once

    var statuses = ReadyStatuses(bob);
    output.WriteLine($"Triple tap: [{string.Join(", ", statuses.Select(s => (int)s))}], error \"{bob.Session.Error}\"");
    statuses.Should().ContainSingle(s => s == HttpStatusCode.OK).And.OnlyContain(s => s == HttpStatusCode.OK || s == HttpStatusCode.Conflict || s == HttpStatusCode.BadRequest);
    (await LedgerAsync(gameId)).Count<V1.PlayerReady>().Should().Be(1, "three taps, one ready");
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  [Fact]
  public async Task Land_four_people_readying_at_once()
  {
    const int tables = 10;
    var tally = new Tally();
    for (var table = 0; table < tables; table++)
    {
      var (gameId, players) = await FourPeopleAsync();

      await Task.WhenAll(players.Select(p => p.ReadyAsync()));   // seat order

      var gaveUp = players.Where(p => p.Session.Error == ConflictMessage).ToList();
      foreach (var player in players)
        tally.Add(player.Http.Exchanges.Where(e => e.Request.EndsWith("/ready")).Select(e => e.Status), gaveUp: gaveUp.Contains(player) ? 1 : 0);
      gaveUp.Select(p => p.Name).Should().BeEmpty("GameSession retries a collided ready quietly until it lands (#95)");

      (await LedgerAsync(gameId)).Count<V1.PlayerReady>().Should().Be(4, "every seat is ready exactly once");
      await AssertSteadyStateAsync(gameId, [.. players]);
      await Fixture.ResetAsync();
    }

    output.WriteLine($"Four people ready at once, {tables} tables: {tally}");
  }

  [Fact]
  public async Task Drop_a_bot_turn_that_lost_the_race_and_move_the_bot_again()
  {
    var (gameId, ann) = await BotLosesTheRaceAsync();

    output.WriteLine($"Bot vs human: leave [{string.Join(", ", ann.Http.Exchanges.Where(e => e.Request.EndsWith("/leave")).Select(e => (int)e.Status))}], " +
      $"bot turns started {Bots.StartedFor(gameId)}, ledger {await LedgerAsync(gameId)}, Error-level lines: {Describe(ErrorLines())}");
    ann.Http.Exchanges.Where(e => e.Request.EndsWith("/leave")).Select(e => e.Status).Should().Equal([HttpStatusCode.OK], "Ann's leave committed first");
    var ledger = await LedgerAsync(gameId);
    ledger.Count<V1.PlayerLeft>().Should().Be(1);
    ledger.Deals(hand: 1).Should().Be(1, "the bot's lost turn appended nothing and the bot dealt again, once");
    Bots.StartedFor(gameId).Should().BeGreaterThanOrEqualTo(2, "the next GameChanged sent the bot a new turn");

    await ann.ReturnAsync();
    await AssertSteadyStateAsync(gameId, [ann]);
  }

  [Fact]
  public async Task Weather_a_storm_of_legal_and_illegal_moves_on_two_tables()
  {
    var (people, peopleAt) = await FourPeopleAsync();
    var (mixed, mixedAt) = await TwoPeopleTwoBotsAsync();
    var everyone = peopleAt.Concat(mixedAt).ToArray();

    var rounds = 0;
    var gaveUp = 0;
    var clock = Stopwatch.StartNew();
    while (clock.Elapsed < StormFor)
    {
      var round = rounds++;
      foreach (var sawConflict in await Task.WhenAll(everyone.Select(p => StormMoveAsync(p, round))))   // seat order, both tables at once
        gaveUp += sawConflict ? 1 : 0;
    }

    var tally = new Tally();
    foreach (var player in everyone)
      tally.Add(player.Http.Exchanges.Where(e => e.Request.StartsWith("POST", StringComparison.Ordinal)).Select(e => e.Status), gaveUp: 0);
    tally.GaveUp(gaveUp);
    var server = Fixture.Responses.All.Where(e => e.Request.StartsWith("POST", StringComparison.Ordinal))
      .GroupBy(e => (int)e.Status).OrderBy(g => g.Key).Select(g => $"{g.Key}: {g.Count()}");
    output.WriteLine($"Storm of {StormFor.TotalSeconds:0}s, {rounds} rounds: {tally}");
    output.WriteLine($"Server POST statuses: {string.Join(", ", server)}");
    output.WriteLine($"Ledgers: people v{(await LedgerAsync(people)).Version}, mixed v{(await LedgerAsync(mixed)).Version}; " +
      $"Error-level lines: {Describe(ErrorLines())}");

    SteadyState.NoServerErrors(Fixture.Responses.All);
    await AssertSteadyStateAsync(people, peopleAt);
    await AssertSteadyStateAsync(mixed, mixedAt);
  }

  // --- 3. Log level ---

  [Fact]
  public async Task Log_no_error_for_a_conflict_the_player_recovers_from()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    Fixture.Logs.Clear();
    Commits.FailWithConcurrencyConflict(gameId);

    await TrackAsync(() => bob.ReadyAsync());

    bob.Session.Error.Should().BeNull("the retry recovered");
    ErrorLines().Should().BeEmpty("a routine 409 is not an error");
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  [Fact]
  public async Task Log_a_bot_turn_that_lost_the_race_as_a_warning_not_an_error()
  {
    var (gameId, ann) = await BotLosesTheRaceAsync();

    ErrorLines().Should().BeEmpty("a bot turn that lost a race to a person is routine: the next GameChanged sends a new one");
    Fixture.Logs.All.Should().Contain(e => e.Category == BotTurnCategory && e.Level == LogLevel.Warning, "the conflict stays visible");
    await ann.ReturnAsync();
    await AssertSteadyStateAsync(gameId, [ann]);
  }

  [Fact]
  public async Task Still_log_a_bot_turn_that_really_failed_as_an_error()
  {
    var (gameId, ann) = await BotTableAsync();
    Bots.Fail(gameId, times: 100);   // fails however often it is tried

    await TrackAsync(() => ann.ReadyAsync());
    await WaitForAsync(() => ErrorLines().Count > 0);

    Bots.FailuresFor(gameId).Should().BePositive();
    output.WriteLine($"A bot turn that failed for real: {Describe(ErrorLines())}");
    ErrorLines().Should().NotBeEmpty("a bot turn lost to a database failure is an error");

    // Issue 464: the first Error line comes long before the turn runs out of retries (GameMessageRetries' cooldowns add
    // up to about 2.6 s). Wait for its dead-letter line too, so that line lands in this test and not in the next one,
    // whose captured logs are cleared at its start (AppFixture.ResetAsync).
    await WaitForAsync(() => DeadLettered(gameId));
  }

  private bool DeadLettered(int gameId) => Fixture.Logs.All.Any(e => e.Category == typeof(GameMessageRetries).FullName
    && e.Properties.GetValueOrDefault("GameId") is int id && id == gameId);

  // --- The storm's moves ---

  /// <summary>
  /// One seat's move in a storm round: the mover makes its legal move (twice at once, a double tap, every other round);
  /// everyone else sends what their stage invites, out of turn (a deal, a bid, trump, a skip, a card, a ready). Returns
  /// whether the player was left with the "try again" message.
  /// </summary>
  private static async Task<bool> StormMoveAsync(ChaosPlayer player, int round)
  {
    if (player.HasLegalMove)
    {
      if (round % 2 == 0)
        await Task.WhenAll(player.MoveAsync(), player.MoveAsync());
      else
        await player.MoveAsync();
      return player.Session.Error == ConflictMessage;
    }

    switch (player.View?.Stage)
    {
      case GameStage.ReadyToDeal:
        await player.DealAsync();
        break;
      case GameStage.Bidding:
        await player.BidAsync(Bid.Pass);
        break;
      case GameStage.SelectingTrump:
        await player.NameTrumpAsync(Suit.Hearts);
        break;
      case GameStage.Exchanging:
        await player.AskPartnerAsync(new PartnerAsk(PartnerCardRequest.Skip, null), null);
        break;
      case GameStage.Playing when player.View.Hand.Count > 0:
        await player.PlayAsync(player.View.Hand[0]);
        break;
      default:
        await player.ReadyAsync();
        break;
    }

    return player.Session.Error == ConflictMessage;
  }

  // --- Tables ---

  /// <summary>
  /// <see cref="ChaosExperiment.BotTableAsync"/>, then a real race: the bot dealer's turn loads the game and waits at
  /// its commit while Ann leaves, so the deal loses the optimistic-concurrency check. Returns once the bot has moved again
  /// and the lost turn's failure has been logged.
  /// </summary>
  private async Task<(int GameId, ChaosPlayer Ann)> BotLosesTheRaceAsync()
  {
    var (gameId, ann) = await BotTableAsync();
    using (var bot = Bots.Hold(gameId))
    {
      await ann.ReadyAsync();
      await bot.Reached;   // the bot dealer's turn waits before it loads the game
    }

    using (var commit = Commits.Hold(gameId))
    {
      await commit.Reached;
      await ann.LeaveAsync().WaitAsync(SteadyState.ConvergenceWindow);   // the held deal does not lock the stream
    }

    await SteadyState.SettleAsync(() => ReadServerAsync(gameId), Pushes, [ann]);
    await WaitForAsync(() => Fixture.Logs.All.Any(e => e.Category == BotTurnCategory && e.Level >= LogLevel.Warning));
    return (gameId, ann);
  }

  /// <summary>A lobby with four people seated through their own pages (Ann, Cid NS; Bob, Dee EW), none ready.</summary>
  private async Task<(int GameId, ChaosPlayer[] Players)> FourPeopleAsync()
  {
    ChaosPlayer[] players = [Player("Ann"), Player("Bob"), Player("Cid"), Player("Dee")];
    var gameId = 0;
    await TrackAsync(async () =>
    {
      gameId = await players[0].CreateGameAsync();
      await players[0].SitDownAsync(Team.NorthSouth);
      foreach (var (player, team) in new[] { (players[1], Team.EastWest), (players[2], Team.NorthSouth), (players[3], Team.EastWest) })
      {
        await player.OpenAsync(gameId);
        await player.SitDownAsync(team);
      }
    });
    await ConvergeAsync(gameId, players);
    return (gameId, players);
  }

  /// <summary>A lobby with Eve (NS) and Fay (EW) seated through their pages, and an Easy bot on each team, people not ready.</summary>
  private async Task<(int GameId, ChaosPlayer[] Players)> TwoPeopleTwoBotsAsync()
  {
    ChaosPlayer[] players = [Player("Eve"), Player("Fay")];
    var gameId = 0;
    await TrackAsync(async () =>
    {
      gameId = await players[0].CreateGameAsync();
      await players[0].SitDownAsync(Team.NorthSouth);
      await players[1].OpenAsync(gameId);
      await players[1].SitDownAsync(Team.EastWest);
      await players[0].AddBotAsync(Team.NorthSouth, BotLevel.Easy);
      await players[0].AddBotAsync(Team.EastWest, BotLevel.Easy);
    });
    await ConvergeAsync(gameId, players);
    return (gameId, players);
  }

  // --- What the run saw ---

  private static IReadOnlyList<HttpStatusCode> ReadyStatuses(ChaosPlayer player) =>
    [.. player.Http.Exchanges.Where(e => e.Request.EndsWith("/ready")).Select(e => e.Status)];

  private static readonly string BotTurnCategory = typeof(Hoss.Features.Bots.BotTurn).FullName!;

  private IReadOnlyList<LogEntry> ErrorLines() => [.. Fixture.Logs.All.Where(e => e.Level >= LogLevel.Error)];

  private static string Describe(IReadOnlyList<LogEntry> lines) =>
    lines.Count == 0 ? "none" : $"{lines.Count} [{string.Join("; ", lines.GroupBy(l => $"{l.Level} {l.Category}: {l.Properties.GetValueOrDefault("{OriginalFormat}")}").Select(g => $"{g.Count()}x {g.Key}"))}]";

  /// <summary>Polls <paramref name="condition"/> (a log line written on another thread) within the convergence window.</summary>
  private static async Task WaitForAsync(Func<bool> condition)
  {
    using var window = new CancellationTokenSource(SteadyState.ConvergenceWindow);
    while (!condition())
      await Task.Delay(TimeSpan.FromMilliseconds(10), window.Token);
  }

  /// <summary>
  /// Commands as the players' <c>GameSession</c>s sent them: every status seen on the wire, how many 409s, about how many
  /// commands met one (a 409 not right after another of the same player's; a double tap blurs this), and how many were
  /// left with the "try again" message (counted by the caller from <c>GameSession.Error</c>).
  /// </summary>
  private sealed class Tally
  {
    private readonly Dictionary<int, int> _statuses = [];
    private int _answered;
    private int _conflicts;
    private int _conflicted;
    private int _gaveUp;

    public void Add(IEnumerable<HttpStatusCode> posts, int gaveUp)
    {
      var previous = HttpStatusCode.OK;
      foreach (var status in posts)
      {
        _statuses[(int)status] = _statuses.GetValueOrDefault((int)status) + 1;
        if (status == HttpStatusCode.Conflict)
        {
          _conflicts++;
          if (previous != HttpStatusCode.Conflict)
            _conflicted++;
        }
        else
          _answered++;
        previous = status;
      }

      _gaveUp += gaveUp;
    }

    public void GaveUp(int count) => _gaveUp += count;

    public override string ToString()
    {
      var commands = _answered + _gaveUp;
      return $"{commands} commands; statuses on the wire {{{string.Join(", ", _statuses.OrderBy(s => s.Key).Select(s => $"{s.Key}: {s.Value}"))}}}; " +
        $"{_conflicts} 409s, about {_conflicted} commands met one, {_gaveUp} left with \"try again\" " +
        $"({(commands == 0 ? 0 : 100.0 * _gaveUp / commands):0.00}% of commands)";
    }
  }
}
