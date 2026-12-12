using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.GivePartnerCard;

// Ann (seat 0) hossed, asked and discarded the 9D in one move; her partner Cid (seat 2) holds 9C KC JD 9H KH JS
// and gives her any card he holds: the ask is only a request (rules 7, 8).
public class GivePartnerCardDeciderShould
{
  private static IReadOnlyList<object> Give(HossGame state, PlayerId player, string card) =>
    Hoss.Features.GivePartnerCard.GivePartnerCardDecider.Decide(
      new Hoss.Features.GivePartnerCard.GivePartnerCard(player, Card.Parse(card)), state);

  private static HossGame AskedFor(Suit trump, PartnerCardRequest request, Suit? suit = null) =>
    Given([.. AnnHosses(trump), Asked(Ann, request, suit), Discarded(Ann, "9D")]);

  [Fact]
  public void Give_the_highest_card_of_the_asked_suit() =>
    Give(AskedFor(Suit.Spades, PartnerCardRequest.BestOf, Suit.Hearts), Cid, "KH").Should().Equal(Gave(Cid, "KH"));

  [Fact]
  public void Let_the_partner_give_a_lower_card_of_the_asked_suit() =>
    // The ask is a request: Cid may keep his KH and give the 9H.
    Give(AskedFor(Suit.Spades, PartnerCardRequest.BestOf, Suit.Hearts), Cid, "9H").Should().Equal(Gave(Cid, "9H"));

  [Fact]
  public void Let_the_partner_give_another_suit_while_holding_the_asked_suit() =>
    Give(AskedFor(Suit.Spades, PartnerCardRequest.BestOf, Suit.Clubs), Cid, "JS").Should().Equal(Gave(Cid, "JS"));

  [Fact]
  public void Let_the_partner_give_a_plain_trump_over_the_left_bar_when_trump_is_asked() =>
    // Clubs trump: JS is the left bar and Cid's best club, but he may give the KC instead.
    Give(AskedFor(Suit.Clubs, PartnerCardRequest.BestOf, Suit.Clubs), Cid, "KC").Should().Equal(Gave(Cid, "KC"));

  [Fact]
  public void Give_the_left_bar_when_trump_is_asked() =>
    Give(AskedFor(Suit.Clubs, PartnerCardRequest.BestOf, Suit.Clubs), Cid, "JS").Should().Equal(Gave(Cid, "JS"));

  [Fact]
  public void Let_a_partner_without_the_asked_suit_give_any_card() =>
    // Clubs trump: Cid's only spade is the JS, which is the left bar (a club), so Cid holds no spade.
    Give(AskedFor(Suit.Clubs, PartnerCardRequest.BestOf, Suit.Spades), Cid, "9H").Should().Equal(Gave(Cid, "9H"));

  [Theory]
  [InlineData("9C")]
  [InlineData("JS")]
  public void Let_the_partner_choose_any_card_for_their_best_card(string card) =>
    Give(AskedFor(Suit.Spades, PartnerCardRequest.BestCard), Cid, card).Should().Equal(Gave(Cid, card));

  [Fact]
  public void Reject_a_card_the_partner_does_not_hold() =>
    Give(AskedFor(Suit.Spades, PartnerCardRequest.BestCard), Cid, "AS").Should().Equal(new CardNotInHand(Cid, Card.Parse("AS")));

  [Fact]
  public void Reject_the_lone_player_giving() =>
    Give(AskedFor(Suit.Spades, PartnerCardRequest.BestCard), Ann, "KD").Should().Equal(new NotYourTurn(Ann, new Seat(2)));

  [Fact]
  public void Reject_the_lone_player_giving_before_asking() =>
    Give(Given(AnnHosses(Suit.Spades)), Ann, "KD").Should().Equal(new NotYourTurn(Ann, new Seat(0)));

  [Fact]
  public void Reject_a_card_before_the_lone_player_asked() =>
    Give(Given(AnnHosses(Suit.Spades)), Cid, "KH").Should().Equal(new NotYourTurn(Cid, new Seat(0)));

  [Fact]
  public void Reject_a_second_card_once_play_opened() =>
    Give(Given([.. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.BestCard), Discarded(Ann, "9D"), Gave(Cid, "KH")]), Cid, "9H")
      .Should().Equal(new WrongStage(GameStage.Exchanging, GameStage.Playing));

  [Fact]
  public void Reject_a_defender() =>
    Give(AskedFor(Suit.Spades, PartnerCardRequest.BestCard), Dee, "AH").Should().Equal(new NotYourTurn(Dee, new Seat(2)));

  [Fact]
  public void Reject_someone_who_is_not_seated() =>
    Give(AskedFor(Suit.Spades, PartnerCardRequest.BestCard), new PlayerId(9), "KH").Should().Equal(new PlayerNotInGame(new PlayerId(9)));

  [Fact]
  public void Reject_a_card_after_the_lone_player_skipped() =>
    Give(Given(AnnPlaysAloneSpades), Cid, "KH").Should().Equal(new WrongStage(GameStage.Exchanging, GameStage.Playing));
}
