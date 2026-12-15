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
  private const int Games = 250;   // seeds; each is played twice, so 500 games a match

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
}
