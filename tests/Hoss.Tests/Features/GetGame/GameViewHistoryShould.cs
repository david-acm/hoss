using Hoss.Domain;
using Hoss.Features.GetGame;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.GetGame;

public class GameViewHistoryShould
{
  private static readonly HossGame AfterTwoHands = Given(
  [
    .. PlayingSpades, .. SpadesTricks(6), new V1.HandScored(Team.NorthSouth, 3, new GameScore(3, 0)),
    new V1.HandDealt(2, new Seat(2), FirstHands), new V1.BiddingWon(Dee, Bid.Two), new V1.TrumpSelected(Dee, Suit.Hearts),
  ]);

  [Fact]
  public void List_every_scored_hand_as_primitives()
  {
    var view = GameView.For(AfterTwoHands, viewer: Ann);

    view.History.Should().Equal(new HandHistoryView(1, Dealer: 1, Bidder: 2, Team.NorthSouth, Bid.One, BidderTricks: 3,
      NorthSouthPoints: 3, EastWestPoints: 0, Totals: new ScoresView(3, 0)));
  }

  [Fact]
  public void Show_the_same_history_to_every_viewer_and_to_a_spectator()
  {
    var forAnn = GameView.For(AfterTwoHands, viewer: Ann).History;

    forAnn.Should().NotBeEmpty();
    GameView.For(AfterTwoHands, viewer: Bob).History.Should().Equal(forAnn);
    GameView.For(AfterTwoHands, viewer: null).History.Should().Equal(forAnn);
  }

  [Fact]
  public void Show_no_history_before_the_first_hand_is_scored() =>
    GameView.For(Given(PlayingSpades), viewer: Ann).History.Should().BeEmpty();
}
