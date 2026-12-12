using Hoss.Domain;

namespace Hoss.Tests.Domain;

// Rule 8: the lone player asks the partner for "your best <suit>" or "your best card".
public class PartnerCardShould
{
  private static Card C(string text) => Card.Parse(text);

  private static Card[] Hand(string cards) => [.. cards.Split(',').Select(C)];

  [Fact]
  public void Give_the_highest_card_of_the_asked_suit()
  {
    var hand = Hand("9H,KH,QH,AS,9C,10D");

    PartnerCard.Allowed(hand, trump: Suit.Spades, askedSuit: Suit.Hearts).Should().Equal(C("KH"));
  }

  [Fact]
  public void Rank_an_off_suit_jack_by_its_rank()
  {
    // Spades trump: JH is just a heart, below the QH.
    var hand = Hand("JH,QH,9H,AS,9C,10D");

    PartnerCard.Allowed(hand, Suit.Spades, Suit.Hearts).Should().Equal(C("QH"));
  }

  [Fact]
  public void Give_the_right_bar_when_trump_is_asked()
  {
    var hand = Hand("AS,JS,JC,KS,9H,10D");

    PartnerCard.Allowed(hand, Suit.Spades, Suit.Spades).Should().Equal(C("JS"));
  }

  [Fact]
  public void Give_the_left_bar_over_the_ace_when_trump_is_asked()
  {
    // Clubs trump: JS is the left bar, so it counts as a club and beats the AC.
    var hand = Hand("AC,JS,KC,9H,10D,QD");

    PartnerCard.Allowed(hand, Suit.Clubs, Suit.Clubs).Should().Equal(C("JS"));
  }

  [Fact]
  public void Not_count_the_left_bar_as_its_printed_suit()
  {
    // Clubs trump, spades asked: JS is the left bar (a club), so the best spade is the 9S.
    var hand = Hand("JS,9S,AC,9H,10D,QD");

    PartnerCard.Allowed(hand, Suit.Clubs, Suit.Spades).Should().Equal(C("9S"));
  }

  [Fact]
  public void Leave_it_to_the_partner_when_they_have_none_of_the_asked_suit()
  {
    // Only the left bar has a spade printed on it, and it is a club: no spade, so any card.
    var hand = Hand("JS,AC,9H,10D,QD,KH");

    PartnerCard.Allowed(hand, Suit.Clubs, Suit.Spades).Should().Equal(hand);
  }

  [Fact]
  public void Leave_it_to_the_partner_when_the_best_card_is_asked()
  {
    var hand = Hand("JS,AC,9H,10D,QD,KH");

    PartnerCard.Allowed(hand, Suit.Clubs, askedSuit: null).Should().Equal(hand);
  }
}
