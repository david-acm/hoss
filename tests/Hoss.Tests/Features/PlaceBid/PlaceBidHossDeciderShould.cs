using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.PlaceBid;

// Hoss and Double Hoss (rules 1, 5 and 6). Bob (seat 1, EastWest) deals, so Cid (NS), Dee (EW, Bob's
// partner), Ann (NS) bid in that order and Bob bids last.
public class PlaceBidHossDeciderShould
{
  private static IReadOnlyList<object> PlaceBid(HossGame state, PlayerId player, Bid bid) =>
    Hoss.Features.PlaceBid.PlaceBidDecider.Decide(new Hoss.Features.PlaceBid.PlaceBid(player, bid), state);

  private static readonly Seat AnnSeat = new(0);
  private static readonly Seat BobSeat = new(1);
  private static readonly Seat DeeSeat = new(3);

  // Rule 5: the dealer is on the other team and has not bid yet, so bidding waits for the overcall.
  [Fact]
  public void Hand_the_dealer_the_last_word_when_the_other_team_calls_Hoss_first() =>
    PlaceBid(After(), Cid, Bid.Hoss).Should().Equal(Placed(Cid, Bid.Hoss));

  [Fact]
  public void Hand_the_dealer_the_last_word_when_the_other_team_calls_Hoss_third() =>
    PlaceBid(After(Placed(Cid, Bid.Two), Placed(Dee, Bid.Pass)), Ann, Bid.Hoss).Should().Equal(Placed(Ann, Bid.Hoss));

  // Rule 6: the dealer's own partner called it, so there is no overcall and bidding ends at once.
  [Fact]
  public void End_bidding_at_once_when_the_dealers_partner_calls_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Four)), Dee, Bid.Hoss).Should().Equal(
      Placed(Dee, Bid.Hoss), new V1.BiddingWon(Dee, Bid.Hoss), new V1.PlayingAlone(Dee, BobSeat));

  [Fact]
  public void End_bidding_when_the_dealer_calls_Hoss_last() =>
    PlaceBid(After(Placed(Cid, Bid.Three), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass)), Bob, Bid.Hoss).Should().Equal(
      Placed(Bob, Bid.Hoss), new V1.BiddingWon(Bob, Bid.Hoss), new V1.PlayingAlone(Bob, DeeSeat));

  [Fact]
  public void Let_a_stuck_dealer_call_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass)), Bob, Bid.Hoss).Should().Equal(
      Placed(Bob, Bid.Hoss), new V1.BiddingWon(Bob, Bid.Hoss), new V1.PlayingAlone(Bob, DeeSeat));

  [Fact]
  public void Give_the_Hoss_to_the_caller_when_the_dealer_passes_on_the_overcall() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss)), Bob, Bid.Pass).Should().Equal(
      Placed(Bob, Bid.Pass), new V1.BiddingWon(Cid, Bid.Hoss), new V1.PlayingAlone(Cid, AnnSeat));

  // Rule 5: the Double Hoss cancels the Hoss; the dealer goes alone and their partner sits out.
  [Fact]
  public void Let_the_dealer_overcall_the_other_teams_Hoss_with_a_Double_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss)), Bob, Bid.DoubleHoss).Should().Equal(
      Placed(Bob, Bid.DoubleHoss), new V1.BiddingWon(Bob, Bid.DoubleHoss), new V1.PlayingAlone(Bob, DeeSeat));

  [Fact]
  public void Let_the_dealer_overcall_a_Hoss_called_after_other_bids() =>
    PlaceBid(After(Placed(Cid, Bid.Two), Placed(Dee, Bid.Three), Placed(Ann, Bid.Hoss)), Bob, Bid.DoubleHoss).Should().Equal(
      Placed(Bob, Bid.DoubleHoss), new V1.BiddingWon(Bob, Bid.DoubleHoss), new V1.PlayingAlone(Bob, DeeSeat));

  [Fact]
  public void Skip_the_seats_between_the_Hoss_and_the_dealer() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss)), Dee, Bid.Pass).Should().Equal(new NotYourTurn(Dee, BobSeat));

  [Fact]
  public void Not_let_the_dealer_bid_a_number_over_a_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss)), Bob, Bid.Six).Should().Equal(new BidTooLow(Bid.Six, Bid.Hoss));

  [Fact]
  public void Not_let_the_dealer_answer_a_Hoss_with_a_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss)), Bob, Bid.Hoss).Should().Equal(new BidTooLow(Bid.Hoss, Bid.Hoss));

  [Fact]
  public void Let_a_Hoss_top_any_numbered_bid() =>
    PlaceBid(After(Placed(Cid, Bid.Six)), Dee, Bid.Hoss).Should().Equal(
      Placed(Dee, Bid.Hoss), new V1.BiddingWon(Dee, Bid.Hoss), new V1.PlayingAlone(Dee, BobSeat));

  // Double Hoss: only the dealer, only over the other team's Hoss.
  [Fact]
  public void Reject_a_Double_Hoss_from_a_player_who_is_not_the_dealer() =>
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
    PlaceBid(After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Hoss), new V1.BiddingWon(Dee, Bid.Hoss), new V1.PlayingAlone(Dee, BobSeat)),
        Ann, Bid.Pass)
      .Should().Equal(new WrongStage(GameStage.Bidding, GameStage.SelectingTrump));
}
