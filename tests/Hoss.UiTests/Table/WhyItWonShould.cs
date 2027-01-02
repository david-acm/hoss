using Hoss.Domain;
using Hoss.Ui.FirstGame;
using Hoss.Ui.Table;
using Hoss.Ui.Text;

namespace Hoss.UiTests.Table;

/// <summary>Why a card won its trick, in one short line: the timeline's winning marbles and Guided mode's hint say it.</summary>
public class WhyItWonShould
{
  private static string Say(Words words, string cards, string winner, Suit trump) =>
    WhyItWon.Say([.. cards.Split(' ').Select(Card.Parse)], Card.Parse(winner), trump, words.Table, c => $"{c}", s => $"{s}");

  /// <summary>The cards are in the order they were played: the first one is the suit to follow.</summary>
  [Theory]
  [InlineData("QS 9S AS KS", "AS", "AS won: the highest in Spades")]
  [InlineData("9D AC KC AS", "9D", "9D won: nobody else had Diamonds")]
  [InlineData("AS KS 9H QS", "9H", "9H won: trump beats Spades")]
  [InlineData("AS 9H QH KS", "QH", "QH won: the highest trump")]
  [InlineData("AH KH 9H 10H", "AH", "AH won: the highest trump")]
  [InlineData("AH JD JH 9H", "JH", "JH won: the jack of trump is highest")]
  [InlineData("AH JD QH 9H", "JD", "JD won: it’s trump, just below JH")]
  [InlineData("AD JD KD 9D", "JD", "JD won: it’s trump, just below JH")]
  [InlineData("JD 9H AH KS", "AH", "AH won: the highest trump")]
  public void SayWhatMadeItTheBest(string cards, string winner, string expected) =>
    Say(Words.English, cards, winner, Suit.Hearts).Should().Be(expected);

  [Theory]
  [InlineData("QS 9S AS KS", "AS", "AS ganó: lo más alto en Spades")]
  [InlineData("9D AC KC AS", "9D", "9D ganó: nadie más tenía Diamonds")]
  [InlineData("AS KS 9H QS", "9H", "9H ganó: el trump les gana a Spades")]
  [InlineData("AS 9H QH KS", "QH", "QH ganó: el trump más alto")]
  [InlineData("AH JD JH 9H", "JH", "JH ganó: la jota de trump es la más alta")]
  [InlineData("AH JD QH 9H", "JD", "JD ganó: es trump, justo debajo de JH")]
  public void SayItInSpanish(string cards, string winner, string expected) =>
    Say(Words.Spanish, cards, winner, Suit.Hearts).Should().Be(expected);

  /// <summary>Every trick of the lesson's four hands has a reason that fits the line above the hand on a small phone.</summary>
  [Fact]
  public void FitTheLineAboveTheHand()
  {
    foreach (var words in new[] { Words.English, Words.Spanish })
      foreach (var hand in FirstGameHand.All)
        foreach (var trick in hand.Tricks)
        {
          var winner = trick.Cards[Enumerable.Range(0, trick.Cards.Count).Single(i => hand.SeatOf(trick.Leader, i) == trick.Winner)];
          var why = WhyItWon.Say([.. trick.Cards], winner, hand.Trump, words.Table, CardText.Short, CardText.Symbol);
          why.Length.Should().BeLessThanOrEqualTo(44, why);
        }
  }
}
