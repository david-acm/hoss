using Hoss.Domain;
using Hoss.Features.GetGame;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.GetGame;

// Ann (seat 0) hossed with Spades trump, asked Cid (seat 2) for his best heart while discarding the 9D, and
// received the KH.
public class GameViewExchangeShould
{
  private static readonly HossGame AskedAndDiscarded = Given([.. AnnHosses(Suit.Spades),
    Asked(Ann, PartnerCardRequest.BestOf, Suit.Hearts), Discarded(Ann, "9D")]);

  private static readonly HossGame Received = HossGame.Fold(AskedAndDiscarded, [Gave(Cid, "KH")]);

  [Fact]
  public void Show_the_lone_player_the_received_card_in_their_hand()
  {
    var view = GameView.For(Received, viewer: Ann);

    view.Stage.Should().Be(GameStage.Playing);
    view.Hand.Should().Equal(Cards("JC KD JH 9S KS KH"));
    view.ReceivedCard.Should().Be(Card.Parse("KH"));
  }

  [Fact]
  public void Show_the_partner_the_card_they_gave() =>
    GameView.For(Received, viewer: Cid).ReceivedCard.Should().Be(Card.Parse("KH"));

  [Fact]
  public void Hide_the_given_card_from_the_defenders_and_spectators()
  {
    var defender = GameView.For(Received, viewer: Bob);
    var spectator = GameView.For(Received, viewer: null);

    defender.ReceivedCard.Should().BeNull();
    defender.Hand.Should().Equal(FirstHands[new Seat(1)]);
    defender.Hand.Should().NotContain(Card.Parse("9D"));
    spectator.ReceivedCard.Should().BeNull();
    spectator.Hand.Should().BeEmpty();
  }

  [Fact]
  public void Show_everyone_the_ask_and_the_card_counts()
  {
    var view = GameView.For(Received, viewer: Dee);

    view.PartnerAsk.Should().Be(new PartnerAsk(PartnerCardRequest.BestOf, Suit.Hearts));
    view.Players.Select(p => (p.Seat, p.Cards)).Should().Equal((0, 6), (1, 6), (2, 5), (3, 6));
  }

  [Fact]
  public void Keep_the_discard_hidden_while_the_partner_picks_a_card()
  {
    GameView.For(AskedAndDiscarded, viewer: Ann).Hand.Should().Equal(Cards("JC KD JH 9S KS"));
    GameView.For(AskedAndDiscarded, viewer: Cid).Hand.Should().Equal(FirstHands[new Seat(2)]);
    GameView.For(AskedAndDiscarded, viewer: Bob).Players.Select(p => p.Cards).Should().Equal(5, 6, 6, 6);
    GameView.For(AskedAndDiscarded, viewer: Cid).ReceivedCard.Should().BeNull();
  }
}
