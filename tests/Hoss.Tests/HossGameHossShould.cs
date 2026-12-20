using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Table;

namespace Hoss.Tests;

public class HossGameHossShould
{
  private static readonly Seat AnnSeat = new(0);
  private static readonly Seat BobSeat = new(1);
  private static readonly Seat CidSeat = new(2);

  [Fact]
  public void Give_the_dealer_the_turn_after_the_other_team_calls_Hoss()
  {
    var game = After(Placed(Cid, Bid.Hoss));

    game.Stage.Should().Be(GameStage.Bidding);
    game.CurrentSeat.Should().Be(BobSeat);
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
