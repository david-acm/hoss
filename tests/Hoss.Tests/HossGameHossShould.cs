using Hoss.Domain;
using Hoss.Features.PlaceBid;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Table;

namespace Hoss.Tests;

public class HossGameHossShould
{
  private static readonly Seat AnnSeat = new(0);
  private static readonly Seat BobSeat = new(1);
  private static readonly Seat CidSeat = new(2);
  private static readonly Seat DeeSeat = new(3);

  [Fact]
  public void Give_the_other_three_the_move_after_a_Hoss_until_each_has_answered()
  {
    var called = After(Placed(Cid, Bid.Hoss));
    var bobAnswered = After(Placed(Cid, Bid.Hoss), Placed(Bob, Bid.DoubleHoss));

    (called.Stage, called.CurrentSeat).Should().Be((GameStage.Bidding, DeeSeat));
    called.ToMove.Should().Equal(DeeSeat, AnnSeat, BobSeat);
    (bobAnswered.Stage, bobAnswered.CurrentSeat).Should().Be((GameStage.Bidding, DeeSeat));
    bobAnswered.ToMove.Should().Equal(DeeSeat, AnnSeat);
  }

  [Fact]
  public void Give_one_seat_the_move_the_rest_of_the_time()
  {
    After(Placed(Cid, Bid.Two)).ToMove.Should().Equal(DeeSeat);
    Lobby.Given(SelectingTrump).ToMove.Should().Equal(CidSeat);
    Lobby.Given(Lobby.FullTable).ToMove.Should().BeEmpty();
  }

  [Fact]
  public void Keep_both_bids_of_a_seat_that_bid_and_then_answered_a_Hoss()
  {
    var game = After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Two), Placed(Ann, Bid.Hoss), Placed(Bob, Bid.Pass), Placed(Dee, Bid.Pass),
      new V1.BiddingWon(Ann, Bid.Hoss), new V1.PlayingAlone(Ann, CidSeat));

    game.Bids.Where(b => b.Seat == DeeSeat).Select(b => b.Bid).Should().Equal(Bid.Two, Bid.Pass);
    (game.WinningBid, game.CurrentSeat).Should().Be((new PlacedBid(Ann, AnnSeat, Bid.Hoss), AnnSeat));
  }

  // Games stored before December 25, 2026: a Hoss was put to the dealer alone, or, by the dealer's team, to nobody.
  [Fact]
  public void Replay_hands_bid_when_only_the_dealer_could_answer_a_Hoss()
  {
    var dealerPassed = After(Placed(Cid, Bid.Hoss), Placed(Bob, Bid.Pass), new V1.BiddingWon(Cid, Bid.Hoss), new V1.PlayingAlone(Cid, AnnSeat));
    var dealerOvercalled = After(Placed(Cid, Bid.Hoss), Placed(Bob, Bid.DoubleHoss),
      new V1.BiddingWon(Bob, Bid.DoubleHoss), new V1.PlayingAlone(Bob, DeeSeat));
    var dealersPartner = After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Hoss), new V1.BiddingWon(Dee, Bid.Hoss), new V1.PlayingAlone(Dee, BobSeat));

    (dealerPassed.Stage, dealerPassed.CurrentSeat, dealerPassed.LoneSeat).Should().Be((GameStage.SelectingTrump, CidSeat, CidSeat));
    (dealerOvercalled.Stage, dealerOvercalled.CurrentSeat, dealerOvercalled.LoneSeat).Should().Be((GameStage.SelectingTrump, BobSeat, BobSeat));
    (dealersPartner.Stage, dealersPartner.CurrentSeat, dealersPartner.LoneSeat).Should().Be((GameStage.SelectingTrump, DeeSeat, DeeSeat));
  }

  /// <summary>
  /// A game stopped on the dealer's answer when the rule changed: its stored snapshot says it is the dealer's turn. All
  /// three may answer now, and the bidding ends once they have.
  /// </summary>
  [Fact]
  public void Carry_on_a_hand_that_was_waiting_for_the_dealers_answer()
  {
    var stored = After(Placed(Cid, Bid.Hoss)) with { CurrentSeat = BobSeat };

    stored.ToMove.Should().Equal(DeeSeat, AnnSeat, BobSeat);
    var answered = HossGame.Fold(stored, PlaceBidDecider.Decide(new PlaceBid(Bob, Bid.Pass), stored));
    var two = HossGame.Fold(answered, PlaceBidDecider.Decide(new PlaceBid(Dee, Bid.Pass), answered));
    var over = HossGame.Fold(two, PlaceBidDecider.Decide(new PlaceBid(Ann, Bid.Pass), two));

    (answered.Stage, answered.CurrentSeat).Should().Be((GameStage.Bidding, DeeSeat));
    (over.Stage, over.CurrentSeat, over.LoneSeat).Should().Be((GameStage.SelectingTrump, CidSeat, CidSeat));
  }

  [Fact]
  public void Record_who_goes_alone_and_who_sits_out()
  {
    var game = After(Placed(Cid, Bid.Hoss), Placed(Bob, Bid.Pass), new V1.BiddingWon(Cid, Bid.Hoss), new V1.PlayingAlone(Cid, AnnSeat));

    game.Stage.Should().Be(GameStage.SelectingTrump);
    game.CurrentSeat.Should().Be(CidSeat);
    game.WinningBid.Should().Be(new PlacedBid(Cid, CidSeat, Bid.Hoss));
    game.LoneSeat.Should().Be(CidSeat);
    game.SittingOut.Should().Be(AnnSeat);
    game.ActiveSeats.Should().Be(ActiveSeats.ForLonePlayer(CidSeat));
  }

  [Fact]
  public void Seat_everyone_when_nobody_goes_alone()
  {
    var game = After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Three), Placed(Ann, Bid.Pass), Placed(Bob, Bid.Pass), new V1.BiddingWon(Dee, Bid.Three));

    game.LoneSeat.Should().BeNull();
    game.SittingOut.Should().BeNull();
    game.ActiveSeats.Should().Be(ActiveSeats.Everyone);
  }

  [Fact]
  public void Bring_everyone_back_for_the_next_hand()
  {
    var game = After(Placed(Cid, Bid.Hoss), Placed(Bob, Bid.Pass), new V1.BiddingWon(Cid, Bid.Hoss), new V1.PlayingAlone(Cid, AnnSeat))
      .NextHand();

    game.LoneSeat.Should().BeNull();
    game.SittingOut.Should().BeNull();
    game.ActiveSeats.Should().Be(ActiveSeats.Everyone);
  }

  // Owner decision 12: Ann's Hoss is set when Bob takes the first trick; the hand ends there and the deal moves on.
  [Fact]
  public void End_a_hoss_set_on_the_first_trick_cleanly()
  {
    var game = Lobby.Given(
    [
      .. AnnPlaysAloneSpades, Played(Dee, "AH"), Played(Ann, "JH"), Played(Bob, "QH"), new V1.TrickWon(new Seat(3)),
      new V1.HandScored(Team.NorthSouth, -12, new GameScore(-12, 0)),
    ]);

    game.Stage.Should().Be(GameStage.ReadyToDeal);
    game.Dealer.Should().Be(CidSeat);
    game.Hands.Should().BeEmpty();
    game.TricksTaken.Should().BeEmpty();
    game.LoneSeat.Should().BeNull();
    game.LastHand.Should().Be(new HandResult(1, new PlacedBid(Ann, AnnSeat, Bid.Hoss), Suit.Spades, AnnSeat, -12, NorthSouthTricks: 0, EastWestTricks: 1));
    game.LastTrick!.Winner.Should().Be(new Seat(3));
    game.History.Should().ContainSingle().Which.Should().Be(
      new ScoredHand(1, BobSeat, new PlacedBid(Ann, AnnSeat, Bid.Hoss), BidderTricks: 0, NorthSouthPoints: -12, EastWestPoints: 0, new GameScore(-12, 0)));
  }
}
