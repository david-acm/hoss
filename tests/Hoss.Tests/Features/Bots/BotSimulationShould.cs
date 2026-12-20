using Hoss.Domain;
using Hoss.Domain.Bots;
using Hoss.Features.Bots;
using Hoss.Features.DealHand;
using static Hoss.Tests.BotTable;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests.Features.Bots;

/// <summary>
/// Whole games of four bots, played purely through <see cref="HossGame.Fold"/> and the slice deciders —
/// the same path the BotTurn handler takes, minus the store. Every game must end with a winner, and no
/// bot move may ever be rejected.
/// </summary>
public class BotSimulationShould
{
  private const int Games = 300;
  private const int MoveLimit = 20_000;

  public static TheoryData<BotLevel, BotLevel> Pairings => new()
  {
    { BotLevel.Easy, BotLevel.Easy },
    { BotLevel.Easy, BotLevel.Medium },
    { BotLevel.Medium, BotLevel.Medium },
  };

  [Theory]
  [MemberData(nameof(Pairings))]
  public void Finish_every_seeded_game_with_a_winner_and_no_rejected_move(BotLevel northSouth, BotLevel eastWest)
  {
    var lone = 0;
    for (var seed = 0; seed < Games; seed++)
    {
      var game = Play(Given(FourBots(northSouth, eastWest, northSouth, eastWest)), seed);

      game.Stage.Should().Be(GameStage.Finished, $"game {seed} ends (hand {game.HandNumber}, scores {game.Scores})");
      game.Winner.Should().NotBeNull();
      game.Scores.Winner.Should().Be(game.Winner);
      lone += game.History.Count(h => h.WinningBid.Bid is Bid.Hoss or Bid.DoubleHoss);
    }

    lone.Should().BePositive("the bots also play Hoss hands, exchange included");
  }

  /// <summary>
  /// A quick check per PR on tables that mix Hard with the other levels, partners of different levels included: every
  /// game finishes, no move rejected. A Hard game is dear (far more so under the coverage run's instrumentation), so the
  /// larger tables and the strength bars run nightly (<see cref="BotStrengthShould"/>, Category=BotStrength).
  /// </summary>
  [Theory]
  [InlineData(BotLevel.Hard, BotLevel.Easy, BotLevel.Medium, BotLevel.Hard)]
  [InlineData(BotLevel.Easy, BotLevel.Hard, BotLevel.Hard, BotLevel.Medium)]
  [InlineData(BotLevel.Hard, BotLevel.Hard, BotLevel.Hard, BotLevel.Hard)]
  public void Finish_a_few_seeded_tables_with_Hard_bots_and_no_rejected_move(BotLevel north, BotLevel east, BotLevel south, BotLevel west)
  {
    for (var seed = 0; seed < QuickHardGames; seed++)
    {
      var game = Play(Given(FourBots(north, east, south, west)), seed);

      game.Stage.Should().Be(GameStage.Finished, $"game {seed} ends (hand {game.HandNumber}, scores {game.Scores})");
      game.Scores.Winner.Should().Be(game.Winner);
    }
  }

  /// <summary>A strength smoke per PR: Hard wins most of a few seeded games against Medium, from both sides.</summary>
  [Fact]
  public void Let_Hard_win_most_of_a_few_games_against_Medium()
  {
    var result = BotMatch.Run(BotLevel.Hard, BotLevel.Medium, QuickHardGames);

    result.Wins.Should().BeGreaterThan(result.Games / 2, result.ToString());
  }

  /// <summary>A bidding smoke per PR: on the same few games Hard is set on under a quarter of the bids it wins.</summary>
  [Fact]
  public void Keep_Hard_from_being_set_on_many_of_a_few_games_bids()
  {
    var result = BotMatch.Run(BotLevel.Hard, BotLevel.Medium, QuickHardGames);

    result.SetRate.Should().BeLessThan(0.25, result.Bidding);
  }

  private const int QuickHardGames = 3;

  /// <summary>
  /// Medium against Easy, from both sides of the table: the Medium team must win clearly more often.
  /// Measured: Medium won all 300 games from either side, and all 300 again for seeds 1000, 5000 and 20000
  /// onwards (Medium against Medium splits about evenly), so the 90% bar is conservative.
  /// </summary>
  [Theory]
  [InlineData(BotLevel.Medium, BotLevel.Easy)]
  [InlineData(BotLevel.Easy, BotLevel.Medium)]
  public void Let_the_Medium_team_win_most_games_against_Easy(BotLevel northSouth, BotLevel eastWest)
  {
    var medium = northSouth == BotLevel.Medium ? Team.NorthSouth : Team.EastWest;

    var wins = Enumerable.Range(0, Games)
      .Count(seed => Play(Given(FourBots(northSouth, eastWest, northSouth, eastWest)), seed).Winner == medium);

    ((double)wins / Games).Should().BeGreaterThan(MediumBeatsEasy, $"Medium won {wins} of {Games}");
  }

  private const double MediumBeatsEasy = 0.9;

  private static HossGame Play(HossGame game, int seed)
  {
    var rng = new Random(seed);
    var shuffler = new Shuffler(new Random(seed));
    for (var moves = 0; moves < MoveLimit && BotTurn.Due(game) is { } turn; moves++)
    {
      var bot = game.Players.Single(p => p.Seat == turn.Seat);
      var move = BotBrain.Decide(BotView.For(game, turn.Seat)!, bot.Bot!.Value, rng);
      var events = BotMoves.Run(move, bot.Id, game, shuffler);

      events.OfType<IHossError>().Should().BeEmpty($"game {seed}, move {moves}: {move} by seat {turn.Seat} is legal");
      game = HossGame.Fold(game, events);
    }
    return game;
  }
}
