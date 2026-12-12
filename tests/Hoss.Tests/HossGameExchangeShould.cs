using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests;

// Ann (seat 0, JC 9D KD JH 9S KS) hosses with Spades trump; Cid (seat 2, 9C KC JD 9H KH JS) sits out.
public class HossGameExchangeShould
{
  private static readonly Seat AnnSeat = new(0);
  private static readonly Seat CidSeat = new(2);
  private static readonly Seat DeeSeat = new(3);

  private static readonly object[] Received =
    [.. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.BestOf, Suit.Hearts), new V1.PartnerCardGiven(Cid, Card.Parse("KH"))];

  [Fact]
  public void Open_the_exchange_for_the_lone_player_once_trump_is_named()
  {
    var game = Given(AnnHosses(Suit.Spades));

    game.Stage.Should().Be(GameStage.Exchanging);
    game.Trump.Should().Be(Suit.Spades);
    game.CurrentSeat.Should().Be(AnnSeat);
    game.TrickLeader.Should().BeNull();
    game.CurrentTrick.Should().BeNull();
  }

  [Fact]
  public void Open_play_at_once_when_the_lone_player_skips()
  {
    var game = Given(AnnPlaysAloneSpades);

    game.Stage.Should().Be(GameStage.Playing);
    game.PartnerAsk.Should().Be(new PartnerAsk(PartnerCardRequest.Skip, null));
    game.TrickLeader.Should().Be(DeeSeat);
    game.CurrentSeat.Should().Be(DeeSeat);
    game.Hands[AnnSeat].Should().HaveCount(6);
  }

  [Fact]
  public void Pass_the_turn_to_the_partner_after_the_ask()
  {
    var game = Given([.. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.BestOf, Suit.Hearts)]);

    game.Stage.Should().Be(GameStage.Exchanging);
    game.PartnerAsk.Should().Be(new PartnerAsk(PartnerCardRequest.BestOf, Suit.Hearts));
    game.CurrentSeat.Should().Be(CidSeat);
  }

  [Fact]
  public void Move_the_given_card_to_the_lone_player_who_discards_next()
  {
    var game = Given(Received);

    game.Stage.Should().Be(GameStage.Exchanging);
    game.Hands[AnnSeat].Should().Equal(Cards("JC 9D KD JH 9S KS KH"));
    game.Hands[CidSeat].Should().Equal(Cards("9C KC JD 9H JS"));
    game.ReceivedCard.Should().Be(Card.Parse("KH"));
    game.CurrentSeat.Should().Be(AnnSeat);
  }

  [Fact]
  public void Open_play_after_the_discard_with_the_lone_player_back_to_six()
  {
    var game = Given([.. Received, new V1.CardDiscarded(Ann, Card.Parse("9D"))]);

    game.Stage.Should().Be(GameStage.Playing);
    game.Hands[AnnSeat].Should().Equal(Cards("JC KD JH 9S KS KH"));
    game.TrickLeader.Should().Be(DeeSeat);
    game.CurrentSeat.Should().Be(DeeSeat);
    game.CurrentTrick!.Active.Count.Should().Be(3);
  }

  [Fact]
  public void Forget_the_exchange_for_the_next_hand()
  {
    var game = Given([.. Received, new V1.CardDiscarded(Ann, Card.Parse("9D"))]).NextHand();

    game.PartnerAsk.Should().BeNull();
    game.ReceivedCard.Should().BeNull();
  }
}
