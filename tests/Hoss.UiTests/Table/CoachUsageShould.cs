using Hoss.Features.Usage;
using Hoss.Ui.Components;
using Hoss.Ui.Table;

namespace Hoss.UiTests.Table;

/// <summary>Each LEARN TO PLAY idea is reported as its own usage event, the steps of the Learn to play funnel.</summary>
public class CoachUsageShould
{
  [Theory]
  [InlineData(CoachTip.Bidding, UsageEvent.CoachBidding)]
  [InlineData(CoachTip.Hoss, UsageEvent.CoachHoss)]
  [InlineData(CoachTip.Trump, UsageEvent.CoachTrump)]
  [InlineData(CoachTip.Bars, UsageEvent.CoachBars)]
  [InlineData(CoachTip.Follow, UsageEvent.CoachFollow)]
  [InlineData(CoachTip.Scoring, UsageEvent.CoachScoring)]
  public void Report_each_tip_as_its_own_step(CoachTip tip, UsageEvent usage) =>
    CoachBubble.UsageOf(tip).Should().Be(usage);

  [Fact]
  public void Give_every_tip_a_step_of_its_own() =>
    Enum.GetValues<CoachTip>().Select(CoachBubble.UsageOf).Should().OnlyHaveUniqueItems();
}
