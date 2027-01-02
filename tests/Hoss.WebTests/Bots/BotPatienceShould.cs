using Hoss.Domain;
using Hoss.Features.Bots;
using Hoss.Features.PlaceBid;
using Hoss.Ui.Table;

namespace Hoss.WebTests.Bots;

/// <summary>
/// The page's patience with a bot (<see cref="BotWatch"/>, in Hoss.Ui) against the bots' own pace (<see cref="BotSettings"/>, on the
/// server): a slower pace must not have every page read the table again at every move.
/// </summary>
public class BotPatienceShould
{
  /// <summary>For the save, the queues and a phone's network.</summary>
  private static readonly TimeSpan Spare = TimeSpan.FromSeconds(1.5);

  private readonly BotSettings _pace = new();

  [Fact]
  public void Outlast_the_slowest_move_a_bot_makes_in_play() =>
    BotWatch.Slow.Should().BeGreaterThan(_pace.MoveDelayMax + _pace.FirstBidDelay + _pace.RevealDelay + Spare);

  [Fact]
  public void Outlast_a_bot_that_waits_for_the_hand_summary_before_it_deals() =>
    BotWatch.SlowDeal.Should().BeGreaterThan(_pace.DealDelay + Spare);

  [Fact]
  public void Outlast_the_usual_time_people_have_to_answer_a_Hoss() =>
    BotWatch.Slow.Should().BeGreaterThan(TimeSpan.FromSeconds(BidRules.HossAnswerSeconds) + HossAnswerTime.Network + Spare);
}
