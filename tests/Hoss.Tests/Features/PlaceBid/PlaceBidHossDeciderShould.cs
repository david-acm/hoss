using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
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

  // Both opponents are asked at the same time: either may answer first, and bidding waits for the other.
  [Theory]
  [InlineData(Bid.Pass)]
  [InlineData(Bid.DoubleHoss)]
  public void Take_either_opponents_answer_first_and_wait_for_the_other(Bid answer)
  {
    PlaceBid(After(Placed(Cid, Bid.Hoss)), Dee, answer).Should().Equal(Placed(Dee, answer));
    PlaceBid(After(Placed(Cid, Bid.Hoss)), Bob, answer).Should().Equal(Placed(Bob, answer));
  }

  [Fact]
  public void Give_the_Hoss_to_the_caller_when_both_opponents_pass() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.Pass)), Bob, Bid.Pass).Should().Equal(
      Placed(Bob, Bid.Pass), new V1.BiddingWon(Cid, Bid.Hoss), new V1.PlayingAlone(Cid, AnnSeat));

  // Rule 5: the Double Hoss cancels the Hoss; whoever gets it goes alone and their partner sits out.
  [Fact]
  public void Give_a_Double_Hoss_to_the_opponent_who_called_it_when_the_other_passes()
  {
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.DoubleHoss)), Bob, Bid.Pass).Should().Equal(
      Placed(Bob, Bid.Pass), new V1.BiddingWon(Dee, Bid.DoubleHoss), new V1.PlayingAlone(Dee, BobSeat));
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.Pass)), Bob, Bid.DoubleHoss).Should().Equal(
      Placed(Bob, Bid.DoubleHoss), new V1.BiddingWon(Bob, Bid.DoubleHoss), new V1.PlayingAlone(Bob, DeeSeat));
  }

  [Fact]
  public void Give_the_Double_Hoss_to_the_last_opponent_to_call_it()
  {
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.DoubleHoss)), Bob, Bid.DoubleHoss).Should().Equal(
      Placed(Bob, Bid.DoubleHoss), new V1.BiddingWon(Bob, Bid.DoubleHoss), new V1.PlayingAlone(Bob, DeeSeat));
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Bob, Bid.DoubleHoss)), Dee, Bid.DoubleHoss).Should().Equal(
      Placed(Dee, Bid.DoubleHoss), new V1.BiddingWon(Dee, Bid.DoubleHoss), new V1.PlayingAlone(Dee, BobSeat));
  }

  [Theory]
  [InlineData(Bid.Pass)]
  [InlineData(Bid.Three)]
  public void Let_an_opponent_who_already_passed_or_bid_overcall(Bid earlier) =>
    PlaceBid(After(Placed(Cid, Bid.Two), Placed(Dee, earlier), Placed(Ann, Bid.Hoss), Placed(Bob, Bid.Pass)), Dee, Bid.DoubleHoss)
      .Should().Equal(Placed(Dee, Bid.DoubleHoss), new V1.BiddingWon(Dee, Bid.DoubleHoss), new V1.PlayingAlone(Dee, BobSeat));

  [Fact]
  public void Let_an_opponent_overcall_the_dealers_own_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.One), Placed(Bob, Bid.Hoss), Placed(Ann, Bid.Pass)), Cid, Bid.DoubleHoss)
      .Should().Equal(Placed(Cid, Bid.DoubleHoss), new V1.BiddingWon(Cid, Bid.DoubleHoss), new V1.PlayingAlone(Cid, AnnSeat));

  [Fact]
  public void Never_ask_the_caller_or_their_partner()
  {
    PlaceBid(After(Placed(Cid, Bid.Hoss)), Ann, Bid.DoubleHoss).Should().Equal(new NotYourTurn(Ann, DeeSeat));
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.DoubleHoss)), Cid, Bid.Pass).Should().Equal(new NotYourTurn(Cid, BobSeat));
  }

  [Theory]
  [InlineData(Bid.Pass, Bid.DoubleHoss)]
  [InlineData(Bid.DoubleHoss, Bid.Pass)]
  [InlineData(Bid.DoubleHoss, Bid.DoubleHoss)]
  public void Not_let_an_opponent_answer_twice(Bid first, Bid second) =>
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Dee, first)), Dee, second).Should().Equal(new NotYourTurn(Dee, BobSeat));

  private static IReadOnlyList<object> TimeUp(HossGame state) => Hoss.Features.PlaceBid.PlaceBidDecider.TimeUp(state);

  // Rule 5: 3 seconds to answer, then whoever has not answered passes.
  [Fact]
  public void Pass_for_both_opponents_when_the_time_is_up() =>
    TimeUp(After(Placed(Cid, Bid.Hoss))).Should().Equal(
      Placed(Dee, Bid.Pass), Placed(Bob, Bid.Pass), new V1.BiddingWon(Cid, Bid.Hoss), new V1.PlayingAlone(Cid, AnnSeat));

  [Fact]
  public void Keep_the_Double_Hoss_already_called_when_the_time_is_up() =>
    TimeUp(After(Placed(Cid, Bid.Hoss), Placed(Bob, Bid.DoubleHoss))).Should().Equal(
      Placed(Dee, Bid.Pass), new V1.BiddingWon(Bob, Bid.DoubleHoss), new V1.PlayingAlone(Bob, DeeSeat));

  [Fact]
  public void Pass_for_an_opponent_who_left_when_the_time_is_up() =>
    TimeUp(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.Pass), new V1.PlayerLeft(Bob, BobSeat))).Should().Equal(
      Placed(Bob, Bid.Pass), new V1.BiddingWon(Cid, Bid.Hoss), new V1.PlayingAlone(Cid, AnnSeat));

  [Fact]
  public void Have_no_time_limit_on_any_other_bid_or_once_the_bidding_is_over()
  {
    TimeUp(After()).Should().BeEmpty();
    TimeUp(After(Placed(Cid, Bid.Six))).Should().BeEmpty();
    TimeUp(Given(SelectingTrump)).Should().BeEmpty();
  }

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
