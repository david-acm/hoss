using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.PlaceBid;

// Hoss and Double Hoss (rules 1, 5 and 6). Bob (seat 1, EastWest) deals, so Cid (NS), Dee (EW, Bob's
// partner), Ann (NS) bid in that order and Bob bids last, until someone calls Hoss.
public class PlaceBidHossDeciderShould
{
  private static IReadOnlyList<object> PlaceBid(HossGame state, PlayerId player, Bid bid) =>
    Hoss.Features.PlaceBid.PlaceBidDecider.Decide(new Hoss.Features.PlaceBid.PlaceBid(player, bid), state);

  private static readonly Seat AnnSeat = new(0);
  private static readonly Seat BobSeat = new(1);
  private static readonly Seat DeeSeat = new(3);

  // Rule 5 (changed 2026-12-25): either opponent of the caller may answer a Hoss, so bidding waits for both.
  [Fact]
  public void Wait_for_the_opponents_when_a_Hoss_is_called_first() =>
    PlaceBid(After(), Cid, Bid.Hoss).Should().Equal(Placed(Cid, Bid.Hoss));

  [Fact]
  public void Wait_for_the_opponents_when_a_Hoss_is_called_third() =>
    PlaceBid(After(Placed(Cid, Bid.Two), Placed(Dee, Bid.Pass)), Ann, Bid.Hoss).Should().Equal(Placed(Ann, Bid.Hoss));

  [Fact]
  public void Wait_for_the_opponents_when_the_dealers_partner_calls_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Four)), Dee, Bid.Hoss).Should().Equal(Placed(Dee, Bid.Hoss));

  [Fact]
  public void Wait_for_the_opponents_when_the_dealer_calls_Hoss_last() =>
    PlaceBid(After(Placed(Cid, Bid.Three), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass)), Bob, Bid.Hoss)
      .Should().Equal(Placed(Bob, Bid.Hoss));

  [Fact]
  public void Let_a_stuck_dealer_call_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass)), Bob, Bid.Hoss)
      .Should().Equal(Placed(Bob, Bid.Hoss));

  [Fact]
  public void Ask_the_second_opponent_when_the_first_passes_on_the_overcall() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss)), Dee, Bid.Pass).Should().Equal(Placed(Dee, Bid.Pass));

  [Fact]
  public void Give_the_Hoss_to_the_caller_when_both_opponents_pass() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.Pass)), Bob, Bid.Pass).Should().Equal(
      Placed(Bob, Bid.Pass), new V1.BiddingWon(Cid, Bid.Hoss), new V1.PlayingAlone(Cid, AnnSeat));

  // Rule 5: the Double Hoss cancels the Hoss; whoever called it goes alone and their partner sits out.
  [Fact]
  public void Let_an_opponent_who_does_not_deal_overcall_with_a_Double_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss)), Dee, Bid.DoubleHoss).Should().Equal(
      Placed(Dee, Bid.DoubleHoss), new V1.BiddingWon(Dee, Bid.DoubleHoss), new V1.PlayingAlone(Dee, BobSeat));

  [Fact]
  public void Let_the_dealer_overcall_the_other_teams_Hoss_after_their_partner_passes() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.Pass)), Bob, Bid.DoubleHoss).Should().Equal(
      Placed(Bob, Bid.DoubleHoss), new V1.BiddingWon(Bob, Bid.DoubleHoss), new V1.PlayingAlone(Bob, DeeSeat));

  [Theory]
  [InlineData(Bid.Pass)]
  [InlineData(Bid.Three)]
  public void Let_an_opponent_who_already_passed_or_bid_overcall(Bid earlier) =>
    PlaceBid(After(Placed(Cid, Bid.Two), Placed(Dee, earlier), Placed(Ann, Bid.Hoss), Placed(Bob, Bid.Pass)), Dee, Bid.DoubleHoss)
      .Should().Equal(Placed(Dee, Bid.DoubleHoss), new V1.BiddingWon(Dee, Bid.DoubleHoss), new V1.PlayingAlone(Dee, BobSeat));

  [Fact]
  public void Let_an_opponent_overcall_the_dealers_own_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.One), Placed(Bob, Bid.Hoss)), Cid, Bid.DoubleHoss)
      .Should().Equal(Placed(Cid, Bid.DoubleHoss), new V1.BiddingWon(Cid, Bid.DoubleHoss), new V1.PlayingAlone(Cid, AnnSeat));

  [Fact]
  public void Never_ask_the_callers_partner() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.Pass)), Ann, Bid.DoubleHoss).Should().Equal(new NotYourTurn(Ann, BobSeat));

  [Fact]
  public void Not_let_the_second_opponent_answer_before_the_first() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss)), Bob, Bid.Pass).Should().Equal(new NotYourTurn(Bob, DeeSeat));

  [Fact]
  public void Not_let_an_opponent_bid_a_number_over_a_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss)), Dee, Bid.Six).Should().Equal(new BidTooLow(Bid.Six, Bid.Hoss));

  [Fact]
  public void Not_let_an_opponent_answer_a_Hoss_with_a_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss)), Dee, Bid.Hoss).Should().Equal(new BidTooLow(Bid.Hoss, Bid.Hoss));

  [Fact]
  public void Let_a_Hoss_top_any_numbered_bid() =>
    PlaceBid(After(Placed(Cid, Bid.Six)), Dee, Bid.Hoss).Should().Equal(Placed(Dee, Bid.Hoss));

  // Double Hoss: only over the other team's Hoss.
  [Fact]
  public void Reject_a_Double_Hoss_from_the_first_bidder() =>
    PlaceBid(After(), Cid, Bid.DoubleHoss).Should().Equal(new DoubleHossNotAllowed(Cid));

  [Fact]
  public void Reject_a_Double_Hoss_from_the_dealer_when_nobody_called_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Two), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass)), Bob, Bid.DoubleHoss)
      .Should().Equal(new DoubleHossNotAllowed(Bob));

  [Fact]
  public void Reject_a_Double_Hoss_from_a_stuck_dealer() =>
    PlaceBid(After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass)), Bob, Bid.DoubleHoss)
      .Should().Equal(new DoubleHossNotAllowed(Bob));

  [Fact]
  public void Reject_any_bid_once_a_Hoss_won_the_bidding() =>
    PlaceBid(After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Hoss), Placed(Ann, Bid.Pass), Placed(Cid, Bid.Pass),
        new V1.BiddingWon(Dee, Bid.Hoss), new V1.PlayingAlone(Dee, BobSeat)), Ann, Bid.Pass)
      .Should().Equal(new WrongStage(GameStage.Bidding, GameStage.SelectingTrump));
}
