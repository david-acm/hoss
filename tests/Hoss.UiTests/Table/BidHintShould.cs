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
    BidHint.For(Cards("AH", "JH", "JD", "KS", "10S", "9C")).Should().Be("≈ 3 tricks if ♥ is trump");
  }

  [Fact]
  public void SayOneTrickInTheSingular()
  {
    // 9♣ 10♣ (0.55) ties 9♦ 10♦; the tie goes to the first suit, clubs.
    BidHint.For(Cards("9C", "10C", "9D", "10D", "9H", "QS")).Should().Be("≈ 1 trick if ♣ is trump");
  }

  [Fact]
  public void NeverPromiseMoreThanTheSixTricksOfAHand()
  {
    // Every trump but the 9 (6.0 by the rule of thumb, more with length): still six at most.
    BidHint.For(Cards("JS", "JC", "AS", "KS", "QS", "10S")).Should().Be("≈ 6 tricks if ♠ is trump");
  }

  [Fact]
  public void SayNothingWithoutCards()
  {
    BidHint.For([]).Should().BeNull();
  }
}
