using Hoss.Domain;
using Xunit.Abstractions;

namespace Hoss.Tests.Features.Bots;

/// <summary>
/// How strong each level is against the others, measured over seeded games (<see cref="BotMatch"/>): each seed is played
/// from both sides of the table. The win rates and margins are written to the test output; the bars are well under what
/// was measured, so the tests say "clearly stronger", not "exactly this strong". Hard games are dear, so this class runs
/// nightly, not per PR (Category=BotStrength: CI, prepush and coverage.sh filter it out; .github/workflows/bot-strength-nightly.yml
/// runs it). Run it locally with <c>dotnet test tests/Hoss.Tests --filter Category=BotStrength</c>.
/// </summary>
[Trait("Category", "BotStrength")]
public class BotStrengthShould(ITestOutputHelper output)
{
  /// <summary>
  /// Seeds per match, each played twice: 300 games for Medium, 500 for Hard. <c>HOSS_BOT_MATCH_SEEDS</c> sets both, to
  /// measure:
  /// with 1000 (2000 games a match) Medium beat Easy 2000 of 2000 (+35.2 points a game) and NorthSouth won 51.2% of Medium
  /// against Medium. Since Hard bids more carefully (2026-12-17; 500 seeds), Hard beat Medium 922 of 1000 (92.2%) and Easy
  /// 500 of 500, was set on 16.8% of the bids it won against Medium, and NorthSouth won 48.4% of Hard against Hard.
  /// </summary>
  private static readonly int? Seeds = int.TryParse(Environment.GetEnvironmentVariable("HOSS_BOT_MATCH_SEEDS"), out var seeds) ? seeds : null;

  private static int Games => Seeds ?? 150;

  private static int HardGames => Seeds ?? 250;

  [Fact]
  public void Let_Medium_beat_Easy_nearly_always()
  {
    var result = BotMatch.Run(BotLevel.Medium, BotLevel.Easy, Games);
    output.WriteLine(result.ToString());

    result.WinRate.Should().BeGreaterThan(0.9, result.ToString());
  }

  /// <summary>Equal levels: by construction each side wins half the doubled games, so what tells is the seats' split.</summary>
  [Fact]
  public void Split_Medium_against_Medium_about_evenly_between_the_seats()
  {
    var northSouth = BotMatch.NorthSouthWins(BotLevel.Medium, BotLevel.Medium, Games * 2);
    output.WriteLine($"Medium vs Medium: NorthSouth won {northSouth} of {Games * 2} ({northSouth / (Games * 2.0):P1})");

    (northSouth / (Games * 2.0)).Should().BeInRange(0.4, 0.6);
  }

  [Fact]
  public void Let_Hard_beat_Easy_nearly_always()
  {
    var result = BotMatch.Run(BotLevel.Hard, BotLevel.Easy, HardGames);
    output.WriteLine(result.ToString());

    result.WinRate.Should().BeGreaterThan(0.9, result.ToString());
  }

  [Fact]
  public void Let_Hard_beat_Medium_clearly()
  {
    var result = BotMatch.Run(BotLevel.Hard, BotLevel.Medium, HardGames);
    output.WriteLine(result.ToString());

    result.WinRate.Should().BeGreaterThan(0.8, result.ToString());
  }

  /// <summary>
  /// A made bid scores the tricks taken whatever was bid, so bidding higher than it can make only risks a set. Hard was set
  /// on a quarter of the bids it won against Medium (Medium about one in nine) until it stopped jumping on a 60% chance and
  /// read the auction.
  /// </summary>
  [Fact]
  public void Keep_Hard_from_being_set_often_against_Medium()
  {
    var result = BotMatch.Run(BotLevel.Hard, BotLevel.Medium, HardGames);
    output.WriteLine(result.ToString());
    output.WriteLine(result.Bidding);

    result.SetRate.Should().BeLessThan(HardSetBar, result.Bidding);
  }

  private const double HardSetBar = 0.18;

  [Fact]
  public void Split_Hard_against_Hard_about_evenly_between_the_seats()
  {
    var northSouth = BotMatch.NorthSouthWins(BotLevel.Hard, BotLevel.Hard, HardGames);
    output.WriteLine($"Hard vs Hard: NorthSouth won {northSouth} of {HardGames} ({(double)northSouth / HardGames:P1})");

    ((double)northSouth / HardGames).Should().BeInRange(0.4, 0.6);
  }

  /// <summary>Tables mixing Hard with the other levels: every game finishes with no move rejected, and Hard goes alone too.</summary>
  [Theory]
  [InlineData(BotLevel.Hard, BotLevel.Easy, BotLevel.Medium, BotLevel.Hard)]
  [InlineData(BotLevel.Easy, BotLevel.Hard, BotLevel.Hard, BotLevel.Medium)]
  [InlineData(BotLevel.Hard, BotLevel.Hard, BotLevel.Hard, BotLevel.Hard)]
  public void Finish_every_seeded_table_with_Hard_bots(BotLevel north, BotLevel east, BotLevel south, BotLevel west)
  {
    var lone = 0;
    for (var seed = 0; seed < MixedGames; seed++)
    {
      var game = BotMatch.Play(Lobby.Given(BotTable.FourBots(north, east, south, west)), seed);

      game.Stage.Should().Be(GameStage.Finished, $"game {seed} ends (hand {game.HandNumber}, scores {game.Scores})");
      lone += game.History.Count(h => h.WinningBid.Bid is Bid.Hoss or Bid.DoubleHoss);
    }
    output.WriteLine($"{north}/{east}/{south}/{west}: {MixedGames} games finished, {lone} hands played alone");

    lone.Should().BePositive("Hard also goes alone, exchange included");
  }

  private static int MixedGames => Seeds ?? 100;
}
