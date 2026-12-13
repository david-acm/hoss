using System.Diagnostics;
using System.Net;
using Hoss.Domain;
using Hoss.WebTests.Harness;
using Hoss.WebTests.Harness.Chaos;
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
  public async Task Answer_injected_conflicts_with_409_and_retry_once(int conflicts)
  {
    var (gameId, ann, bob) = await LobbyAsync();
    var before = await LedgerAsync(gameId);
    Commits.FailWithConcurrencyConflict(gameId, conflicts);

    await bob.ReadyAsync();

    var statuses = ReadyStatuses(bob);
    output.WriteLine($"{conflicts} injected conflict(s), first tap: [{string.Join(", ", statuses.Select(s => (int)s))}], " +
      $"error \"{bob.Session.Error}\", {ErrorLines().Count} Error-level line(s)");
    if (conflicts == 1)
    {
      statuses.Should().Equal([HttpStatusCode.Conflict, HttpStatusCode.OK], "the one retry recovers from a single conflict");
      bob.Session.Error.Should().BeNull();
      (await LedgerAsync(gameId)).Count<V1.PlayerReady>().Should().Be(1);
    }
    else
    {
      statuses.Should().Equal([HttpStatusCode.Conflict, HttpStatusCode.Conflict], "GameSession sends a command at most twice");
      bob.Session.Error.Should().Be(ConflictMessage, "a second conflict is shown, not swallowed");
      SteadyState.NothingAppended(before, await LedgerAsync(gameId));

      await bob.ReadyAsync();   // the player taps again, as the message asks
      bob.Session.Error.Should().BeNull();
    }

    (await LedgerAsync(gameId)).Count<V1.PlayerReady>().Should().Be(1, "the ready lands exactly once");
    await AssertSteadyStateAsync(gameId, [ann, bob]);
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

      foreach (var player in players)
        tally.Add(player, player.Http.Exchanges.Where(e => e.Request.EndsWith("/ready")).Select(e => e.Status));
      var gaveUp = players.Where(p => p.Session.Error == ConflictMessage).ToList();
      foreach (var player in gaveUp)
        await player.ReadyAsync();   // they tap again, as the message asks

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
    ledger.Count<V1.HandDealt>().Should().Be(1, "the bot's lost turn appended nothing and the bot dealt again, once");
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
    var clock = Stopwatch.StartNew();
    while (clock.Elapsed < StormFor)
    {
      var round = rounds++;
      await Task.WhenAll(everyone.Select(p => StormMoveAsync(p, round)));   // seat order, both tables at once
    }

    var tally = new Tally();
    foreach (var player in everyone)
      tally.Add(player, player.Http.Exchanges.Where(e => e.Request.StartsWith("POST", StringComparison.Ordinal)).Select(e => e.Status));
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
  }

  // --- The storm's moves ---

  /// <summary>
  /// One seat's move in a storm round: the mover makes its legal move (twice at once, a double tap, every other round);
  /// everyone else sends what their stage invites, out of turn (a deal, a bid, trump, a skip, a card, a ready).
  /// </summary>
  private static async Task StormMoveAsync(ChaosPlayer player, int round)
  {
    if (player.HasLegalMove)
    {
      if (round % 2 == 0)
        await Task.WhenAll(player.MoveAsync(), player.MoveAsync());
      else
        await player.MoveAsync();
      return;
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
  /// Commands as the players' <c>GameSession</c>s sent them: every status seen, how many commands met a conflict, and of
  /// those how many the one retry turned into an answer (200 or 400) and how many got a second 409 (shown to the player).
  /// A 409 is always followed by the same command's resend, the next POST that player sent.
  /// </summary>
  private sealed class Tally
  {
    private readonly Dictionary<int, int> _statuses = [];
    private int _sent;
    private int _conflicted;
    private int _gaveUp;

    public void Add(ChaosPlayer player, IEnumerable<HttpStatusCode> posts)
    {
      var list = posts.ToList();
      for (var i = 0; i < list.Count; i++)
      {
        _statuses[(int)list[i]] = _statuses.GetValueOrDefault((int)list[i]) + 1;
        _sent++;
        if (list[i] != HttpStatusCode.Conflict)
          continue;
        _conflicted++;
        if (i + 1 < list.Count)
        {
          i++;
          _statuses[(int)list[i]] = _statuses.GetValueOrDefault((int)list[i]) + 1;
          if (list[i] == HttpStatusCode.Conflict)
            _gaveUp++;
        }
      }
    }

    public override string ToString() =>
      $"{_sent} commands; statuses on the wire {{{string.Join(", ", _statuses.OrderBy(s => s.Key).Select(s => $"{s.Key}: {s.Value}"))}}}; " +
      $"{_conflicted} met a 409, {_conflicted - _gaveUp} recovered by the retry, {_gaveUp} got a second 409 " +
      $"({(_sent == 0 ? 0 : 100.0 * _gaveUp / _sent):0.00}% of commands)";
  }
}
