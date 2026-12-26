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
  private static readonly Seat CidSeat = new(2);
  private static readonly Seat DeeSeat = new(3);

  // Rule 5 (changed 2026-12-25): anyone else may answer a Hoss, so bidding waits for all three.
  [Fact]
  public void Wait_for_the_others_when_a_Hoss_is_called_first() =>
    PlaceBid(After(), Cid, Bid.Hoss).Should().Equal(Placed(Cid, Bid.Hoss));

  [Fact]
  public void Wait_for_the_others_when_a_Hoss_is_called_third() =>
    PlaceBid(After(Placed(Cid, Bid.Two), Placed(Dee, Bid.Pass)), Ann, Bid.Hoss).Should().Equal(Placed(Ann, Bid.Hoss));

  [Fact]
  public void Wait_for_the_others_when_the_dealers_partner_calls_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Four)), Dee, Bid.Hoss).Should().Equal(Placed(Dee, Bid.Hoss));

  [Fact]
  public void Wait_for_the_others_when_the_dealer_calls_Hoss_last() =>
    PlaceBid(After(Placed(Cid, Bid.Three), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass)), Bob, Bid.Hoss)
      .Should().Equal(Placed(Bob, Bid.Hoss));

  [Fact]
  public void Let_a_stuck_dealer_call_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass)), Bob, Bid.Hoss)
      .Should().Equal(Placed(Bob, Bid.Hoss));

  // The other three are asked at the same time: anyone may answer first, and bidding waits for the rest.
  [Theory]
  [InlineData(Bid.Pass)]
  [InlineData(Bid.DoubleHoss)]
  public void Take_anyones_answer_first_and_wait_for_the_others(Bid answer)
  {
    foreach (var player in new[] { Dee, Ann, Bob })
      PlaceBid(After(Placed(Cid, Bid.Hoss)), player, answer).Should().Equal(Placed(player, answer));
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Bob, Bid.DoubleHoss)), Ann, answer).Should().Equal(Placed(Ann, answer));
  }

  [Fact]
  public void Give_the_Hoss_to_the_caller_when_everyone_passes() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass)), Bob, Bid.Pass).Should().Equal(
      Placed(Bob, Bid.Pass), new V1.BiddingWon(Cid, Bid.Hoss), new V1.PlayingAlone(Cid, AnnSeat));

  // Rule 5: the Double Hoss cancels the Hoss; whoever gets it goes alone and their partner sits out.
  [Fact]
  public void Give_a_Double_Hoss_to_the_opponent_who_called_it_when_the_others_pass()
  {
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.DoubleHoss), Placed(Ann, Bid.Pass)), Bob, Bid.Pass).Should().Equal(
      Placed(Bob, Bid.Pass), new V1.BiddingWon(Dee, Bid.DoubleHoss), new V1.PlayingAlone(Dee, BobSeat));
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass)), Bob, Bid.DoubleHoss).Should().Equal(
      Placed(Bob, Bid.DoubleHoss), new V1.BiddingWon(Bob, Bid.DoubleHoss), new V1.PlayingAlone(Bob, DeeSeat));
  }

  [Fact]
  public void Let_the_callers_partner_take_the_Hoss_over_and_sit_the_caller_out() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Ann, Bid.DoubleHoss), Placed(Dee, Bid.Pass)), Bob, Bid.Pass).Should().Equal(
      Placed(Bob, Bid.Pass), new V1.BiddingWon(Ann, Bid.DoubleHoss), new V1.PlayingAlone(Ann, CidSeat));

  [Fact]
  public void Give_the_Double_Hoss_to_the_last_player_to_call_it()
  {
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.DoubleHoss), Placed(Ann, Bid.DoubleHoss)), Bob, Bid.DoubleHoss).Should().Equal(
      Placed(Bob, Bid.DoubleHoss), new V1.BiddingWon(Bob, Bid.DoubleHoss), new V1.PlayingAlone(Bob, DeeSeat));
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Bob, Bid.DoubleHoss), Placed(Dee, Bid.DoubleHoss)), Ann, Bid.DoubleHoss).Should().Equal(
      Placed(Ann, Bid.DoubleHoss), new V1.BiddingWon(Ann, Bid.DoubleHoss), new V1.PlayingAlone(Ann, CidSeat));
  }

  [Theory]
  [InlineData(Bid.Pass)]
  [InlineData(Bid.Three)]
  public void Let_a_player_who_already_passed_or_bid_overcall(Bid earlier) =>
    PlaceBid(After(Placed(Cid, Bid.Two), Placed(Dee, earlier), Placed(Ann, Bid.Hoss), Placed(Bob, Bid.Pass), Placed(Cid, Bid.Pass)), Dee, Bid.DoubleHoss)
      .Should().Equal(Placed(Dee, Bid.DoubleHoss), new V1.BiddingWon(Dee, Bid.DoubleHoss), new V1.PlayingAlone(Dee, BobSeat));

  [Fact]
  public void Let_an_opponent_overcall_the_dealers_own_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.One), Placed(Bob, Bid.Hoss), Placed(Ann, Bid.Pass), Placed(Dee, Bid.Pass)), Cid, Bid.DoubleHoss)
      .Should().Equal(Placed(Cid, Bid.DoubleHoss), new V1.BiddingWon(Cid, Bid.DoubleHoss), new V1.PlayingAlone(Cid, AnnSeat));

  [Fact]
  public void Never_ask_the_caller_to_answer_their_own_Hoss() =>
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.DoubleHoss)), Cid, Bid.DoubleHoss).Should().Equal(new NotYourTurn(Cid, AnnSeat));

  [Theory]
  [InlineData(Bid.Pass, Bid.DoubleHoss)]
  [InlineData(Bid.DoubleHoss, Bid.Pass)]
  [InlineData(Bid.DoubleHoss, Bid.DoubleHoss)]
  public void Not_let_a_player_answer_twice(Bid first, Bid second) =>
    PlaceBid(After(Placed(Cid, Bid.Hoss), Placed(Dee, first)), Dee, second).Should().Equal(new NotYourTurn(Dee, AnnSeat));

  private static IReadOnlyList<object> TimeUp(HossGame state) => Hoss.Features.PlaceBid.PlaceBidDecider.TimeUp(state);

  /// <summary>The time in force when the Hoss was called is kept with it, so a later change of the setting leaves that Hoss alone.</summary>
  [Fact]
  public void Keep_the_time_to_answer_with_the_Hoss_and_with_no_other_bid()
  {
    var decide = (HossGame state, PlayerId player, Bid bid) =>
      Hoss.Features.PlaceBid.PlaceBidDecider.Decide(new Hoss.Features.PlaceBid.PlaceBid(player, bid), state, hossAnswerSeconds: 8);

    decide(After(), Cid, Bid.Two).Should().Equal(Placed(Cid, Bid.Two));
    decide(After(), Cid, Bid.Hoss).Should().Equal(Placed(Cid, Bid.Hoss) with { AnswerSeconds = 8 });
    decide(After(Placed(Cid, Bid.Hoss) with { AnswerSeconds = 5 }), Dee, Bid.DoubleHoss).Should().Equal(Placed(Dee, Bid.DoubleHoss));
  }

  // Rule 5: a few seconds to answer, then whoever has not answered passes.
  [Fact]
  public void Pass_for_everyone_when_the_time_is_up() =>
    TimeUp(After(Placed(Cid, Bid.Hoss))).Should().Equal(
      Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass), Placed(Bob, Bid.Pass), new V1.BiddingWon(Cid, Bid.Hoss), new V1.PlayingAlone(Cid, AnnSeat));

  [Fact]
  public void Keep_the_Double_Hoss_already_called_when_the_time_is_up() =>
    TimeUp(After(Placed(Cid, Bid.Hoss), Placed(Bob, Bid.DoubleHoss))).Should().Equal(
      Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass), new V1.BiddingWon(Bob, Bid.DoubleHoss), new V1.PlayingAlone(Bob, DeeSeat));

  [Fact]
  public void Pass_for_a_player_who_left_when_the_time_is_up() =>
    TimeUp(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass), new V1.PlayerLeft(Bob, BobSeat))).Should().Equal(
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

  // Double Hoss: only over a Hoss.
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
