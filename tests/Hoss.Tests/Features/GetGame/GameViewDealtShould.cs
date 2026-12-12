using Hoss.Domain;
using Hoss.Features.GetGame;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.GetGame;

public class GameViewDealtShould
{
  [Fact]
  public void Show_a_player_their_own_six_dealt_cards_and_only_a_count_for_the_others()
  {
    var view = GameView.For(After(Placed(Cid, Bid.Two)), viewer: Dee);   // Dee, seat 3

    view.Hand.Should().Equal(FirstHands[new Seat(3)]);
    view.Players.Select(p => (p.Seat, p.Cards)).Should().Equal((0, 6), (1, 6), (2, 6), (3, 6));
  }

  [Fact]
  public void Show_the_deal_and_the_bidding_to_everyone()
  {
    var view = GameView.For(After(Placed(Cid, Bid.Two)), viewer: null);

    view.Hand.Should().BeEmpty();
    view.Stage.Should().Be(GameStage.Bidding);
    view.HandNumber.Should().Be(1);
    view.Dealer.Should().Be(1);
    view.CurrentSeat.Should().Be(3);
    view.Bids.Should().Equal(new BidView(Cid.Value, 2, Bid.Two));
    view.WinningBid.Should().BeNull();
    view.Scores.Should().Be(new ScoresView(0, 0));
  }

  [Fact]
  public void Show_the_winning_bid_once_bidding_is_won() =>
    GameView.For(After(
        Placed(Cid, Bid.Pass), Placed(Dee, Bid.Three), Placed(Ann, Bid.Pass), Placed(Bob, Bid.Pass),
        new HossEvents.V1.BiddingWon(Dee, Bid.Three)), viewer: null)
      .WinningBid.Should().Be(new BidView(Dee.Value, 3, Bid.Three));

  [Fact]
  public void Show_everyone_who_plays_alone_and_who_sits_out()
  {
    var view = GameView.For(After(
        Placed(Cid, Bid.Hoss), Placed(Bob, Bid.Pass),
        new HossEvents.V1.BiddingWon(Cid, Bid.Hoss), new HossEvents.V1.PlayingAlone(Cid, new Seat(0))), viewer: null);

    view.LoneSeat.Should().Be(2);
    view.SittingOut.Should().Be(0);
  }

  [Fact]
  public void Show_nobody_alone_in_a_normal_hand()
  {
    var view = GameView.For(After(Placed(Cid, Bid.Two)), viewer: null);

    view.LoneSeat.Should().BeNull();
    view.SittingOut.Should().BeNull();
  }
}
