using Hoss.Features.Usage;
using Hoss.Ui.Components;
using Hoss.Ui.Table;

namespace Hoss.UiTests.Table;

/// <summary>Each LEARN TO PLAY step is reported as its own usage event, the steps of the Learn to play funnel.</summary>
public class CoachUsageShould
{
  [Theory]
  [InlineData(CoachTip.Seats, UsageEvent.CoachSeats)]
  [InlineData(CoachTip.Deal, UsageEvent.CoachDeal)]
  [InlineData(CoachTip.Bidding, UsageEvent.CoachBidding)]
  [InlineData(CoachTip.YourBid, UsageEvent.CoachYourBid)]
  [InlineData(CoachTip.Hoss, UsageEvent.CoachHoss)]
  [InlineData(CoachTip.Trump, UsageEvent.CoachTrump)]
  [InlineData(CoachTip.Ladder, UsageEvent.CoachBars)]
  [InlineData(CoachTip.OtherSuits, UsageEvent.CoachOtherSuits)]
  [InlineData(CoachTip.Lead, UsageEvent.CoachLead)]
  [InlineData(CoachTip.Follow, UsageEvent.CoachFollow)]
  [InlineData(CoachTip.Scoring, UsageEvent.CoachScoring)]
  public void Report_each_step_as_its_own_event(CoachTip tip, UsageEvent usage) =>
    CoachBubble.UsageOf(tip).Should().Be(usage);

  [Fact]
  public void Give_every_step_an_event_of_its_own() =>
    Enum.GetValues<CoachTip>().Select(CoachBubble.UsageOf).Should().OnlyHaveUniqueItems();
}
