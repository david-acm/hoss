using Hoss.Domain;
using Hoss.Domain.Bots;
using Hoss.Features.Bots;
using Hoss.Features.DealHand;
using static Hoss.Tests.BotTable;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests.Features.Bots;

/// <summary>
/// Whole seeded games of four bots, played purely through <see cref="HossGame.Fold"/> and the slice deciders (the path
/// the BotTurn handler takes, minus the store). Seed <c>n</c> shuffles and decides with <c>new Random(n)</c>, so a match
/// replays exactly. A match plays each seed twice, once with each level on NorthSouth, so who deals first (seat 1,
/// EastWest) evens out.
/// </summary>
public static class BotMatch
{
  private const int MoveLimit = 20_000;

  /// <summary>One game: the levels sit NorthSouth (seats 0 and 2) and EastWest (seats 1 and 3).</summary>
  public static HossGame Play(BotLevel northSouth, BotLevel eastWest, int seed) =>
    Play(Given(FourBots(northSouth, eastWest, northSouth, eastWest)), seed);

  /// <summary>Plays <paramref name="game"/> on until no bot has a move; every move must be accepted.</summary>
  public static HossGame Play(HossGame game, int seed)
  {
    var rng = new Random(seed);
    var shuffler = new Shuffler(new Random(seed));
    for (var moves = 0; moves < MoveLimit && BotTurn.Due(game) is { } turn; moves++)
    {
      var bot = game.Players.Single(p => p.Seat == turn.Seat);
      var move = BotBrain.Decide(BotView.For(game, turn.Seat)!, bot.Bot!.Value, rng);
      var events = BotMoves.Run(move, bot.Id, game, shuffler);

      if (events.OfType<IHossError>().FirstOrDefault() is { } error)
        throw new InvalidOperationException($"game {seed}, move {moves}: {move} by seat {turn.Seat} ({bot.Bot}) was rejected: {error}");
      game = HossGame.Fold(game, events);
    }
    return game;
  }

  /// <summary>How many of <paramref name="games"/> seeded games NorthSouth won.</summary>
  public static int NorthSouthWins(BotLevel northSouth, BotLevel eastWest, int games, int firstSeed = 0) =>
    Enumerable.Range(firstSeed, games).Count(seed => Play(northSouth, eastWest, seed).Winner == Team.NorthSouth);

  /// <summary>
  /// <paramref name="games"/> seeds from <paramref name="firstSeed"/>, each played twice (<paramref name="level"/> on
  /// NorthSouth, then on EastWest): how often <paramref name="level"/>'s team won and by how much, and how often it was
  /// set on the bids it won.
  /// </summary>
  public static MatchResult Run(BotLevel level, BotLevel opponent, int games, int firstSeed = 0)
  {
    var wins = 0;
    var margin = 0L;
    var hands = 0L;
    var bids = new SortedDictionary<Bid, BidRecord>();
    for (var seed = firstSeed; seed < firstSeed + games; seed++)
    {
      foreach (var side in new[] { Team.NorthSouth, Team.EastWest })
      {
        var game = side == Team.NorthSouth ? Play(level, opponent, seed) : Play(opponent, level, seed);
        if (game.Stage != GameStage.Finished)
          throw new InvalidOperationException($"game {seed} did not finish (hand {game.HandNumber}, scores {game.Scores})");

        var ours = side == Team.NorthSouth ? game.Scores.NorthSouth : game.Scores.EastWest;
        var theirs = side == Team.NorthSouth ? game.Scores.EastWest : game.Scores.NorthSouth;
        wins += game.Winner == side ? 1 : 0;
        margin += ours - theirs;
        hands += game.History.Count;
        foreach (var hand in game.History.Where(h => h.BiddingTeam == side))
        {
          var points = side == Team.NorthSouth ? hand.NorthSouthPoints : hand.EastWestPoints;
          var record = bids.GetValueOrDefault(hand.WinningBid.Bid);
          bids[hand.WinningBid.Bid] = new(record.Won + 1, record.Set + (points < 0 ? 1 : 0));
        }
      }
    }
    return new MatchResult(level, opponent, games * 2, wins, margin / (games * 2.0), hands / (games * 2.0)) { Bids = bids };
  }
}

/// <summary>A match's outcome, seen from <paramref name="Level"/>'s team.</summary>
public sealed record MatchResult(BotLevel Level, BotLevel Opponent, int Games, int Wins, double AverageMargin, double AverageHands)
{
  public double WinRate => (double)Wins / Games;

  /// <summary>Per winning bid, the hands <see cref="Level"/>'s team played with it and how many of them it was set on.</summary>
  public IReadOnlyDictionary<Bid, BidRecord> Bids { get; init; } = new Dictionary<Bid, BidRecord>();

  /// <summary>The share of the bids it won that it was set on (lost points on).</summary>
  public double SetRate => (double)Bids.Values.Sum(b => b.Set) / Math.Max(1, Bids.Values.Sum(b => b.Won));

  /// <summary>The bids won and set, all and by bid: "set on 225 of 1313 bids won (17.1%); Three 46/422 (10.9%), …".</summary>
  public string Bidding =>
    $"{Level} set on {Bids.Values.Sum(b => b.Set)} of {Bids.Values.Sum(b => b.Won)} bids won ({SetRate:P1}); "
    + string.Join(", ", Bids.Select(b => $"{b.Key} {b.Value.Set}/{b.Value.Won} ({(double)b.Value.Set / b.Value.Won:P1})"));

  public override string ToString() =>
    $"{Level} vs {Opponent}: won {Wins} of {Games} ({WinRate:P1}), average margin {AverageMargin:+0.0;-0.0} points, {AverageHands:0.0} hands a game";
}

/// <summary>How many hands a team played with one winning bid, and how many of them it was set on.</summary>
public readonly record struct BidRecord(int Won, int Set);
