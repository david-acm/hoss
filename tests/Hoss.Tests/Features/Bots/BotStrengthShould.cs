using Hoss.Domain;
using Xunit.Abstractions;

namespace Hoss.Tests.Features.Bots;

/// <summary>
/// How strong each level is against the others, measured over seeded games (<see cref="BotMatch"/>): each seed is played
/// from both sides of the table. The win rates and margins are written to the test output; the bars are well under what
/// was measured, so the tests say "clearly stronger", not "exactly this strong".
/// </summary>
public class BotStrengthShould(ITestOutputHelper output)
{
  /// <summary>
  /// Seeds per match, each played twice: 300 games for Medium, 50 for Hard (a Hard game costs about 40 times a Medium
  /// one, and far more under the coverage run's instrumentation). <c>HOSS_BOT_MATCH_SEEDS</c> sets both, to measure:
  /// with 1000 (2000 games a match) Medium beat Easy 2000 of 2000 (+35.2 points a game), Hard beat Medium 1911 of 2000
  /// (95.6%, +22.7) and Easy 2000 of 2000 (+36.1); NorthSouth won 51.2% of Medium against Medium and 50.4% of Hard
  /// against Hard (not a test: four Hard bots are played by <see cref="BotSimulationShould"/>).
  /// </summary>
  private static readonly int? Seeds = int.TryParse(Environment.GetEnvironmentVariable("HOSS_BOT_MATCH_SEEDS"), out var seeds) ? seeds : null;

  private static int Games => Seeds ?? 150;

  private static int HardGames => Seeds ?? 25;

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
    output.WriteLine($"Medium vs Medium: NorthSouth won {northSouth} of {Games * 2} ({(double)northSouth / (Games * 2):P1})");

    ((double)northSouth / (Games * 2)).Should().BeInRange(0.4, 0.6);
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
}
