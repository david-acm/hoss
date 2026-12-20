using Hoss.Domain;

namespace Hoss.Tests.Domain;

// Ported from the legacy CardShould.CompareCorrectly, plus the effective-suit rules the legacy
// SuitComparer got wrong (the left bar follows trump, never its printed suit).
public class TrumpsShould
{
  private static Card C(string text) => Card.Parse(text);

  [Theory]
  [InlineData(Suit.Clubs, Suit.Spades)]
  [InlineData(Suit.Spades, Suit.Clubs)]
  [InlineData(Suit.Diamonds, Suit.Hearts)]
  [InlineData(Suit.Hearts, Suit.Diamonds)]
  public void Pair_each_suit_with_the_other_of_its_colour(Suit suit, Suit sameColour) =>
    Trumps.SameColour(suit).Should().Be(sameColour);

  [Theory]
  [InlineData(Suit.Spades, "JS", "JC")]
  [InlineData(Suit.Clubs, "JC", "JS")]
  [InlineData(Suit.Hearts, "JH", "JD")]
  [InlineData(Suit.Diamonds, "JD", "JH")]
  public void Name_the_right_and_left_bar_for_each_trump(Suit trump, string rightBar, string leftBar)
  {
    Deck.All.Where(c => Trumps.IsRightBar(c, trump)).Should().Equal(C(rightBar));
    Deck.All.Where(c => Trumps.IsLeftBar(c, trump)).Should().Equal(C(leftBar));
  }

  [Theory]
  [InlineData(Suit.Spades)]
  [InlineData(Suit.Clubs)]
  [InlineData(Suit.Hearts)]
  [InlineData(Suit.Diamonds)]
  public void Count_seven_trumps_the_six_of_the_suit_plus_the_left_bar(Suit trump)
  {
    var trumps = Deck.All.Where(c => Trumps.IsTrump(c, trump)).ToList();

    trumps.Should().HaveCount(7);
    trumps.Should().OnlyContain(c => c.Suit == trump || Trumps.IsLeftBar(c, trump));
  }

  [Fact]
  public void Treat_the_left_bar_as_a_trump_and_never_as_its_printed_suit()
  {
    Trumps.EffectiveSuit(C("JC"), Suit.Spades).Should().Be(Suit.Spades);
    Trumps.EffectiveSuit(C("JS"), Suit.Spades).Should().Be(Suit.Spades);
    Trumps.EffectiveSuit(C("AC"), Suit.Spades).Should().Be(Suit.Clubs);
    Trumps.EffectiveSuit(C("JH"), Suit.Spades).Should().Be(Suit.Hearts);
  }

  [Fact]
  public void Order_the_whole_deck_with_spades_trump_like_the_legacy_comparer()
  {
    var ordered = Deck.All.OrderByDescending(c => c, Trumps.Comparer(Suit.Spades)).ToList();

    ordered.Take(7).Should().Equal(C("JS"), C("JC"), C("AS"), C("KS"), C("QS"), C("10S"), C("9S"));
    ordered.Skip(7).Select(c => c.Rank).Should().Equal(
      Rank.Ace, Rank.Ace, Rank.Ace,
      Rank.King, Rank.King, Rank.King,
      Rank.Queen, Rank.Queen, Rank.Queen,
      Rank.Jack, Rank.Jack,
      Rank.Ten, Rank.Ten, Rank.Ten,
      Rank.Nine, Rank.Nine, Rank.Nine);
  }

  [Theory]
  [InlineData(Suit.Hearts, "JH,JD,AH,KH,QH,10H,9H")]
  [InlineData(Suit.Diamonds, "JD,JH,AD,KD,QD,10D,9D")]
  [InlineData(Suit.Clubs, "JC,JS,AC,KC,QC,10C,9C")]
  public void Rank_right_bar_then_left_bar_then_the_rest_of_trump(Suit trump, string expected)
  {
    var trumps = Deck.All.Where(c => Trumps.IsTrump(c, trump))
      .OrderByDescending(c => c, Trumps.Comparer(trump));

    trumps.Select(c => c.ToString()).Should().Equal(expected.Split(','));
  }

  [Fact]
  public void Let_any_trump_beat_the_led_suit_and_the_led_suit_beat_an_off_suit()
  {
    var comparer = Trumps.Comparer(Suit.Spades, led: Suit.Hearts);

    comparer.Compare(C("9S"), C("AH")).Should().BePositive();
    comparer.Compare(C("9H"), C("AD")).Should().BePositive();
    comparer.Compare(C("AD"), C("KC")).Should().Be(0, "neither follows the led suit nor is trump");
  }

  [Theory]
  [InlineData("9H,AH,KH,QH", Suit.Spades, 1)]   // highest of the led suit
  [InlineData("9H,AH,9S,KH", Suit.Spades, 2)]   // any trump beats the led suit
  [InlineData("AS,KS,JC,QS", Suit.Spades, 2)]   // left bar beats the ace of trump
  [InlineData("JC,JS,AS,KS", Suit.Spades, 1)]   // right bar beats the left bar
  [InlineData("9D,AC,AH,AS", Suit.Hearts, 2)]   // off-suit aces are worthless; the trump wins
  [InlineData("9D,AC,KH,10D", Suit.Spades, 3)]  // no trump: the led suit's highest
  public void Pick_the_trick_winner(string trick, Suit trump, int expectedIndex) =>
    Trumps.WinningPlay(trick.Split(',').Select(C).ToList(), trump).Should().Be(expectedIndex);

  [Fact]
  public void Treat_a_led_left_bar_as_trump_when_picking_the_winner()
  {
    // Spades trump, the left bar (JC) is led: the clubs that follow are NOT following the led suit.
    var trick = new[] { C("JC"), C("AC"), C("9S"), C("KC") };

    Trumps.WinningPlay(trick, Suit.Spades).Should().Be(0);
    Trumps.WinningPlay([C("9S"), C("AC"), C("JC"), C("KC")], Suit.Spades).Should().Be(2);
  }

  [Fact]
  public void Refuse_to_pick_the_winner_of_an_empty_trick()
  {
    var act = () => Trumps.WinningPlay(Array.Empty<Card>(), Suit.Spades);

    act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("trick.Count");
  }

  [Fact]
  public void Allow_any_card_when_leading()
  {
    var hand = new[] { C("JS"), C("AH"), C("9D") };

    Trumps.LegalPlays(hand, led: null, Suit.Clubs).Should().Equal(hand);
  }

  [Fact]
  public void Require_following_the_led_suit_when_possible()
  {
    var hand = new[] { C("AH"), C("9H"), C("KD"), C("AS") };

    Trumps.LegalPlays(hand, led: C("10H"), Suit.Clubs).Should().Equal(C("AH"), C("9H"));
  }

  [Fact]
  public void Allow_any_card_when_void_in_the_led_suit()
  {
    var hand = new[] { C("KD"), C("AS"), C("9C") };

    Trumps.LegalPlays(hand, led: C("10H"), Suit.Clubs).Should().Equal(hand);
  }

  [Fact]
  public void Make_the_left_bar_follow_a_trump_lead()
  {
    // Spades trump, a spade led: JC (left bar) is a trump, so it must follow; AC must not.
    var hand = new[] { C("JC"), C("AC"), C("KD") };

    Trumps.LegalPlays(hand, led: C("9S"), Suit.Spades).Should().Equal(C("JC"));
  }

  [Fact]
  public void Not_let_the_left_bar_follow_its_printed_suit()
  {
    // Spades trump, a club led: JC is a trump, not a club. Holding no other club, anything goes.
    var hand = new[] { C("JC"), C("KD") };

    Trumps.LegalPlays(hand, led: C("AC"), Suit.Spades).Should().Equal(hand);
  }

  [Fact]
  public void Not_count_the_left_bar_as_following_its_printed_suit_when_a_real_club_is_held()
  {
    var hand = new[] { C("JC"), C("9C"), C("KD") };

    Trumps.LegalPlays(hand, led: C("AC"), Suit.Spades).Should().Equal(C("9C"));
  }
}
