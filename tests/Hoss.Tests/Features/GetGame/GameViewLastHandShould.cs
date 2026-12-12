using Hoss.Domain;
using Hoss.Features.GetGame;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.GetGame;

public class GameViewLastHandShould
{
  private static readonly object[] HandOver = [.. PlayingSpades, .. SpadesTricks(6), new V1.HandScored(Team.NorthSouth, 3, new GameScore(3, 0))];

  [Fact]
  public void Show_the_last_trick_and_the_hand_summary_until_the_next_deal()
  {
    var view = GameView.For(Given(HandOver), viewer: Ann);

    view.Stage.Should().Be(GameStage.ReadyToDeal);
    view.CurrentTrick.Should().BeNull();
    view.LastTrick.Should().BeEquivalentTo(new TrickView(1,
      [new PlayView(1, Card.Parse("10D")), new PlayView(2, Card.Parse("9H")), new PlayView(3, Card.Parse("10H")), new PlayView(0, Card.Parse("9D"))],
      WonBy: 1));
    view.LastHand.Should().BeEquivalentTo(new HandResultView(1, new BidView(3, 2, Bid.One), Team.NorthSouth, Suit.Spades,
      LoneSeat: null, Points: 3, Tricks: new TricksView(3, 3)));
  }

  [Fact]
  public void Show_no_hand_summary_once_the_next_hand_is_dealt()
  {
    var view = GameView.For(Given([.. HandOver, new V1.HandDealt(2, new Seat(2), FirstHands)]), viewer: Ann);

    view.LastTrick.Should().BeNull();
    view.LastHand.Should().BeNull();
  }
}
