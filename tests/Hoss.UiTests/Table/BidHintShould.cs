using Hoss.Domain;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// Guided mode's bid hint: about how many tricks your own hand takes with its best trump, as the Medium bot reckons
/// it (HandStrength), worded as an estimate, never as a bid to make.
/// </summary>
public class BidHintShould
{
  [Fact]
  public void SayAboutHowManyTricksTheHandTakesWithItsBestTrump()
  {
    // Both red jacks and the ace of hearts, a guarded king of spades, no diamonds once the left bar is a heart: 3.25.
    BidHint.For(Cards("AH", "JH", "JD", "KS", "10S", "9C")).Should().Be($"≈ 3 tricks if {CardText.Symbol(Suit.Hearts)} is trump");
  }

  [Fact]
  public void SayOneTrickInTheSingular()
  {
    // 9♣ 10♣ (0.55) ties 9♦ 10♦; the tie goes to the first suit, clubs.
    BidHint.For(Cards("9C", "10C", "9D", "10D", "9H", "QS")).Should().Be($"≈ 1 trick if {CardText.Symbol(Suit.Clubs)} is trump");
  }

  [Fact]
  public void RoundTheEstimateToTheNearestTrick()
  {
    // The six best spades: 3.7 by rank, 0.8 for length, 0.9 for three empty suits = 5.4. A rule of thumb, not a promise.
    BidHint.For(Cards("JS", "JC", "AS", "KS", "QS", "10S")).Should().Be($"≈ 5 tricks if {CardText.Symbol(Suit.Spades)} is trump");
  }

  [Fact]
  public void SayNothingWithoutCards()
  {
    BidHint.For([]).Should().BeNull();
  }
}
