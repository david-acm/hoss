using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.PlaceBid;

// Ports BidShould.*: error events replace the legacy exceptions. Bob (seat 1) deals, so Cid, Dee, Ann
// bid in that order and Bob bids last.
public class PlaceBidDeciderShould
{
  private static IReadOnlyList<object> PlaceBid(HossGame state, PlayerId player, Bid bid) =>
    Hoss.Features.PlaceBid.PlaceBidDecider.Decide(new Hoss.Features.PlaceBid.PlaceBid(player, bid), state);

  // BidShould.RaiseBidEvent / AddBidToRound
  [Fact]
  public void Let_the_player_left_of_the_dealer_bid_first() =>
    PlaceBid(After(), Cid, Bid.Two).Should().Equal(Placed(Cid, Bid.Two));

  // BidShould.AllowPlayersToPass
  [Fact]
  public void Let_a_player_pass() =>
    PlaceBid(After(), Cid, Bid.Pass).Should().Equal(Placed(Cid, Bid.Pass));

  [Fact]
  public void Let_a_player_pass_after_a_higher_bid() =>
    PlaceBid(After(Placed(Cid, Bid.Four)), Dee, Bid.Pass).Should().Equal(Placed(Dee, Bid.Pass));

  [Fact]
  public void Let_a_player_bid_higher_than_every_earlier_bid() =>
    PlaceBid(After(Placed(Cid, Bid.One), Placed(Dee, Bid.Pass)), Ann, Bid.Six).Should().Equal(Placed(Ann, Bid.Six));

  // BidShould.RaiseBidCompletedEvent
  [Fact]
  public void Award_the_bidding_to_the_highest_bid_after_the_fourth_bid() =>
    PlaceBid(After(Placed(Cid, Bid.One), Placed(Dee, Bid.Three), Placed(Ann, Bid.Pass)), Bob, Bid.Pass)
      .Should().Equal(Placed(Bob, Bid.Pass), new V1.BiddingWon(Dee, Bid.Three));

  [Fact]
  public void Award_the_bidding_to_the_dealer_when_the_dealer_bids_highest() =>
    PlaceBid(After(Placed(Cid, Bid.One), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Two)), Bob, Bid.Five)
      .Should().Equal(Placed(Bob, Bid.Five), new V1.BiddingWon(Bob, Bid.Five));

  // BidShould.ThrowInvalidEntityExceptionWhenBidLowerThanOthers
  [Fact]
  public void Reject_a_bid_lower_than_an_earlier_bid() =>
    PlaceBid(After(Placed(Cid, Bid.Four)), Dee, Bid.Two).Should().Equal(new BidTooLow(Bid.Two, Bid.Four));

  [Fact]
  public void Reject_a_bid_equal_to_an_earlier_bid() =>
    PlaceBid(After(Placed(Cid, Bid.Three), Placed(Dee, Bid.Pass)), Ann, Bid.Three)
      .Should().Equal(new BidTooLow(Bid.Three, Bid.Three));

  // BidShould.…OutOfTurn
  [Fact]
  public void Reject_a_bid_out_of_turn() =>
    PlaceBid(After(Placed(Cid, Bid.One)), Ann, Bid.Two).Should().Equal(new NotYourTurn(Ann, new Seat(3)));

  [Fact]
  public void Make_the_dealer_bid_last() =>
    PlaceBid(After(), Bob, Bid.One).Should().Equal(new NotYourTurn(Bob, new Seat(2)));

  // BidShould.…PLayerNotInGame
  [Fact]
  public void Reject_someone_who_is_not_seated() =>
    PlaceBid(After(), new PlayerId(9), Bid.One).Should().Equal(new PlayerNotInGame(new PlayerId(9)));

  // BidShould.NotRaiseBidEventWhenRoundHasNotStarted
  [Fact]
  public void Reject_a_bid_before_the_hand_is_dealt() =>
    PlaceBid(Given(ReadyToDeal), Cid, Bid.One).Should().Equal(new WrongStage(GameStage.Bidding, GameStage.ReadyToDeal));

  [Fact]
  public void Reject_a_bid_in_the_lobby() =>
    PlaceBid(Given(FullTable), Cid, Bid.One).Should().Equal(new WrongStage(GameStage.Bidding, GameStage.Lobby));

  // BidShould.NotAllowBidsOutOfBiddingStage
  [Fact]
  public void Reject_a_bid_once_bidding_is_won() =>
    PlaceBid(
        After(Placed(Cid, Bid.One), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass), Placed(Bob, Bid.Pass), new V1.BiddingWon(Cid, Bid.One)),
        Cid, Bid.Two)
      .Should().Equal(new WrongStage(GameStage.Bidding, GameStage.SelectingTrump));

  // New: stick the dealer (rule 4). Legacy let the first bidder "win" with a Pass.
  [Fact]
  public void Not_let_the_dealer_pass_when_the_first_three_passed() =>
    PlaceBid(After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass)), Bob, Bid.Pass)
      .Should().Equal(new DealerMustBid(Bob));

  [Fact]
  public void Give_the_stuck_dealer_the_bidding_at_one() =>
    PlaceBid(After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass)), Bob, Bid.One)
      .Should().Equal(Placed(Bob, Bid.One), new V1.BiddingWon(Bob, Bid.One));

  [Fact]
  public void Let_the_dealer_pass_when_someone_bid() =>
    PlaceBid(After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.One)), Bob, Bid.Pass)
      .Should().Equal(Placed(Bob, Bid.Pass), new V1.BiddingWon(Ann, Bid.One));

  [Fact]
  public void Let_a_non_dealer_pass_when_everyone_before_passed() =>
    PlaceBid(After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass)), Ann, Bid.Pass).Should().Equal(Placed(Ann, Bid.Pass));

  // Hoss / Double Hoss come later (rules 1, 5–8).
  [Theory]
  [InlineData(Bid.Hoss)]
  [InlineData(Bid.DoubleHoss)]
  public void Not_take_a_Hoss_yet(Bid bid) =>
    PlaceBid(After(), Cid, bid).Should().Equal(new HossNotSupportedYet(bid));

  [Theory]
  [InlineData(7)]
  [InlineData(-1)]
  public void Reject_a_bid_that_does_not_exist(int value) =>
    PlaceBid(After(), Cid, (Bid)value).Should().Equal(new UnknownBid((Bid)value));
}
