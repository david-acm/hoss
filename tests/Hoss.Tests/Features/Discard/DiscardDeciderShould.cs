using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.Discard;

// Ann (seat 0, JC 9D KD JH 9S KS) hossed with Spades trump and received Cid's KH; she discards one (rule 7).
public class DiscardDeciderShould
{
  private static IReadOnlyList<object> Discard(HossGame state, PlayerId player, string card) =>
    Hoss.Features.Discard.DiscardDecider.Decide(new Hoss.Features.Discard.Discard(player, Card.Parse(card)), state);

  private static readonly object[] Received =
    [.. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.BestOf, Suit.Hearts), new V1.PartnerCardGiven(Cid, Card.Parse("KH"))];

  [Fact]
  public void Let_the_lone_player_discard_a_dealt_card() =>
    Discard(Given(Received), Ann, "9D").Should().Equal(new V1.CardDiscarded(Ann, Card.Parse("9D")));

  [Fact]
  public void Let_the_lone_player_discard_the_card_just_received() =>
    Discard(Given(Received), Ann, "KH").Should().Equal(new V1.CardDiscarded(Ann, Card.Parse("KH")));

  [Fact]
  public void Reject_a_card_the_lone_player_does_not_hold() =>
    Discard(Given(Received), Ann, "AS").Should().Equal(new CardNotInHand(Ann, Card.Parse("AS")));

  [Fact]
  public void Reject_a_discard_before_the_partners_card_is_in() =>
    Discard(Given(AnnHosses(Suit.Spades)), Ann, "9D").Should().Equal(new NoCardToDiscard(Ann));

  [Fact]
  public void Reject_a_discard_while_the_partner_is_choosing() =>
    Discard(Given([.. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.BestCard)]), Ann, "9D")
      .Should().Equal(new NotYourTurn(Ann, new Seat(2)));

  [Fact]
  public void Reject_the_partner_discarding() =>
    Discard(Given(Received), Cid, "9C").Should().Equal(new NotYourTurn(Cid, new Seat(0)));

  [Fact]
  public void Reject_someone_who_is_not_seated() =>
    Discard(Given(Received), new PlayerId(9), "9D").Should().Equal(new PlayerNotInGame(new PlayerId(9)));

  [Fact]
  public void Reject_a_second_discard() =>
    Discard(Given([.. Received, new V1.CardDiscarded(Ann, Card.Parse("9D"))]), Ann, "JH")
      .Should().Equal(new WrongStage(GameStage.Exchanging, GameStage.Playing));
}
