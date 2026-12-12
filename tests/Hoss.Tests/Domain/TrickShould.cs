using Hoss.Domain;

namespace Hoss.Tests.Domain;

// Trick play, including the applicable legacy PlayCardShould cases (follow suit, sloughing when void,
// the left bar following trump, the winner leading next) and the 3-card tricks of a Hoss.
public class TrickShould
{
  private static Card C(string text) => Card.Parse(text);

  private static Card[] Hand(string cards) => [.. cards.Split(',').Select(C)];

  private static Seat S(int number) => new(number);

  private static Trick Played(Seat leader, Suit trump, ActiveSeats active, string cards)
  {
    var trick = Trick.Start(leader, trump, active);
    foreach (var card in cards.Split(',').Select(C))
      trick = trick.With(trick.NextToPlay!.Value, card);
    return trick;
  }

  [Fact]
  public void Start_empty_with_the_leader_to_play()
  {
    var trick = Trick.Start(S(1), Suit.Spades, ActiveSeats.Everyone);

    trick.Plays.Should().BeEmpty();
    trick.Led.Should().BeNull();
    trick.IsComplete.Should().BeFalse();
    trick.NextToPlay.Should().Be(S(1));
  }

  [Fact]
  public void Record_each_card_in_order_with_its_seat()
  {
    var trick = Played(S(3), Suit.Spades, ActiveSeats.Everyone, "AH,9H");

    trick.Plays.Should().Equal(new Play(S(3), C("AH")), new Play(S(0), C("9H")));
    trick.Led.Should().Be(C("AH"));
    trick.NextToPlay.Should().Be(S(1));
  }

  [Fact]
  public void Complete_with_four_cards_at_a_full_table()
  {
    var three = Played(S(0), Suit.Spades, ActiveSeats.Everyone, "AH,9H,KH");
    three.IsComplete.Should().BeFalse();

    var four = three.With(S(3), C("QH"));
    four.IsComplete.Should().BeTrue();
    four.NextToPlay.Should().BeNull();
  }

  [Fact]
  public void Complete_with_three_cards_when_a_partner_sits_out()
  {
    // Seat 0 hosses, seat 2 sits out: 1 leads, then 3, then 0.
    var trick = Played(S(1), Suit.Spades, ActiveSeats.ForLonePlayer(S(0)), "AH,9H,KH");

    trick.Plays.Select(p => p.Seat).Should().Equal(S(1), S(3), S(0));
    trick.IsComplete.Should().BeTrue();
    trick.Winner.Should().Be(new Play(S(1), C("AH")));
  }

  [Fact]
  public void Refuse_a_card_once_complete()
  {
    var trick = Played(S(0), Suit.Spades, ActiveSeats.Everyone, "AH,9H,KH,QH");

    trick.Invoking(t => t.With(S(0), C("10H"))).Should().Throw<InvalidOperationException>();
  }

  [Fact]
  public void Refuse_a_card_from_a_seat_out_of_turn()
  {
    var trick = Trick.Start(S(0), Suit.Spades, ActiveSeats.Everyone);

    trick.Invoking(t => t.With(S(1), C("AH"))).Should().Throw<ArgumentException>();
  }

  [Fact]
  public void Refuse_a_card_from_the_seat_that_sits_out()
  {
    var trick = Trick.Start(S(1), Suit.Spades, ActiveSeats.ForLonePlayer(S(0)));

    trick.Invoking(t => t.With(S(2), C("AH"))).Should().Throw<ArgumentException>();
  }

  [Fact]
  public void Not_have_a_winner_before_it_is_complete()
  {
    var trick = Played(S(0), Suit.Spades, ActiveSeats.Everyone, "AH,9H");

    trick.Invoking(t => t.Winner).Should().Throw<InvalidOperationException>();
  }

  [Theory]
  [InlineData("9H,AH,KH,QH", Suit.Spades, 1)]   // highest of the led suit
  [InlineData("9H,AH,9S,KH", Suit.Spades, 2)]   // any trump beats the led suit
  [InlineData("AS,KS,JC,QS", Suit.Spades, 2)]   // the left bar beats the ace of trump
  [InlineData("JC,JS,AS,KS", Suit.Spades, 1)]   // the right bar beats the left bar
  [InlineData("9D,AC,AH,KD", Suit.Spades, 3)]   // off-suit aces cannot win
  [InlineData("JC,AC,KC,QC", Suit.Spades, 0)]   // a led left bar is trump; the clubs do not follow it
  public void Name_the_seat_that_wins(string cards, Suit trump, int winningSeat)
  {
    var trick = Played(S(0), trump, ActiveSeats.Everyone, cards);

    trick.Winner.Seat.Should().Be(S(winningSeat));
  }

  [Fact]
  public void Let_the_winner_lead_the_next_trick()
  {
    // Legacy PlayCardShould.MakeWinnerTheNextPlayer. Seat 2 leads; seat 0 (the third card) trumps in.
    var trick = Played(S(2), Suit.Clubs, ActiveSeats.Everyone, "KH,AH,9C,QH");

    trick.Winner.Should().Be(new Play(S(0), C("9C")));
    trick.NextLeader.Should().Be(S(0));
  }

  [Fact]
  public void Allow_any_card_to_the_leader()
  {
    var hand = Hand("JS,AH,9D");

    Trick.Start(S(0), Suit.Clubs, ActiveSeats.Everyone).LegalPlays(hand).Should().Equal(hand);
  }

  [Fact]
  public void Only_allow_cards_that_follow_the_led_suit_when_the_player_can()
  {
    // Legacy PlayCardShould.NotAllowToPlayACardThatDoesNotFollowSuit.
    var trick = Played(S(0), Suit.Clubs, ActiveSeats.Everyone, "10H");
    var hand = Hand("AH,9H,KD,AS");

    trick.LegalPlays(hand).Should().Equal(C("AH"), C("9H"));
    trick.IsLegal(C("KD"), hand).Should().BeFalse();
    trick.IsLegal(C("9H"), hand).Should().BeTrue();
  }

  [Fact]
  public void Allow_any_card_when_the_player_is_void_in_the_led_suit()
  {
    // Legacy PlayCardShould.AllowDifferentSuitWhenNotAvailable.
    var trick = Played(S(0), Suit.Clubs, ActiveSeats.Everyone, "10H");
    var hand = Hand("KD,AS,9C");

    trick.LegalPlays(hand).Should().Equal(hand);
    trick.IsLegal(C("AS"), hand).Should().BeTrue();
  }

  [Fact]
  public void Make_a_held_left_bar_follow_a_trump_lead()
  {
    // Legacy PlayCardShould.NotAllowACardThatDoesNotFollowSuitWhenALeftBarIsAvailable: hearts trump,
    // JH led, 9H, 9S, and the fourth player holds the left bar (JD), so AD is not allowed.
    var trick = Played(S(0), Suit.Hearts, ActiveSeats.Everyone, "JH,9H,9S");
    var hand = Hand("AD,JD,KC");

    trick.IsLegal(C("AD"), hand).Should().BeFalse();
    trick.LegalPlays(hand).Should().Equal(C("JD"));
  }

  [Fact]
  public void Not_let_the_left_bar_follow_its_printed_suit()
  {
    // Legacy bug: spades trump, a club led; JC is a trump, so a hand holding 9C must play the 9C.
    var trick = Played(S(0), Suit.Spades, ActiveSeats.Everyone, "AC");

    trick.LegalPlays(Hand("JC,9C,KD")).Should().Equal(C("9C"));
    trick.LegalPlays(Hand("JC,KD")).Should().Equal(C("JC"), C("KD"));
  }

  [Fact]
  public void Not_let_cards_of_the_left_bars_printed_suit_follow_a_led_left_bar()
  {
    // Spades trump, the left bar (JC) led: it asks for trump, so the clubs in hand do not follow it.
    var trick = Played(S(0), Suit.Spades, ActiveSeats.Everyone, "JC");

    trick.LegalPlays(Hand("AC,9S,KD")).Should().Equal(C("9S"));
  }
}
