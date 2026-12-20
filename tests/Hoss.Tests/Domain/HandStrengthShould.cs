using Hoss.Domain;
using Hoss.Domain.Bots;

namespace Hoss.Tests.Domain;

/// <summary>
/// The Medium bot's estimate of a hand (pinned before it moved to Hoss.Shared, where the bid hint reads it too): the
/// numbers are the rules of thumb the bot bids by, so a change here changes how the bots bid.
/// </summary>
public class HandStrengthShould
{
  private static IReadOnlyList<Card> Hand(params string[] cards) => [.. cards.Select(Card.Parse)];

  // Both black jacks and the ace of spades, a guarded king of diamonds, no clubs once the left bar counts as a spade.
  private static readonly IReadOnlyList<Card> Bars = Hand("JS", "JC", "AS", "9H", "10D", "KD");

  [Fact]
  public void LiveInHossSharedSoTheUiCanReadItToo()
  {
    // The bid hint (Hoss.Ui) estimates a hand the way the Medium bot does; Hoss.Ui never references Hoss.
    typeof(HandStrength).Assembly.GetName().Name.Should().Be("Hoss.Shared");
    typeof(HandStrength).Namespace.Should().Be("Hoss.Domain");
  }

  [Fact]
  public void OrderTheTrumpsFromTheRightBarDown()
  {
    HandStrength.TrumpOrder(Suit.Hearts).Select(c => c.ToString())
      .Should().Equal("JH", "JD", "AH", "KH", "QH", "10H", "9H");
  }

  [Fact]
  public void CountTrumpsByRankLengthGuardedKingsAndVoids()
  {
    // 1.0 + 0.85 + 0.7 (three trumps) + 0.2 (one past the second) + 0.2 (KD guarded) + 0.3 (no clubs left)
    HandStrength.Tricks(Bars, Suit.Spades).Should().BeApproximately(3.25, 1e-9);
  }

  [Fact]
  public void CountTheSameJacksForLessWithTheOtherBlackSuitAsTrump()
  {
    // JC right bar 1.0 + JS left bar 0.85, the ace of spades a side ace 0.7, KD guarded 0.2.
    HandStrength.Tricks(Bars, Suit.Clubs).Should().BeApproximately(2.75, 1e-9);
  }

  [Fact]
  public void CountAKingBesideItsAceForMoreThanAGuardedKing()
  {
    // JS 1.0 + 9S 0.25; AH a side ace 0.7 and KH beside it 0.4; 9D and 9C nothing.
    HandStrength.Tricks(Hand("JS", "9S", "AH", "KH", "9D", "9C"), Suit.Spades).Should().BeApproximately(2.35, 1e-9);
  }

  [Fact]
  public void CountNoGuardForTwoSideCardsWithoutAKing()
  {
    // JS 1.0 + 9S 0.25; QH and 10H are two hearts but no king to guard; QD and 9C nothing.
    HandStrength.Tricks(Hand("JS", "9S", "QH", "10H", "QD", "9C"), Suit.Spades).Should().BeApproximately(1.25, 1e-9);
  }

  [Fact]
  public void CountNothingForAKingOnItsOwn()
  {
    // JS 1.0 + 9S 0.25; KH alone is no guarded king; AD a side ace 0.7; 9D and 9C nothing.
    HandStrength.Tricks(Hand("JS", "9S", "KH", "AD", "9D", "9C"), Suit.Spades).Should().BeApproximately(1.95, 1e-9);
  }

  [Fact]
  public void CountAVoidWithTwoTrumpsToRuffIt()
  {
    // JS 1.0 + 9S 0.25 (no length bonus at two); AH and AD 0.7 each; no clubs and two trumps to ruff them 0.3.
    HandStrength.Tricks(Hand("JS", "9S", "AH", "9H", "AD", "9D"), Suit.Spades).Should().BeApproximately(2.95, 1e-9);
  }

  [Fact]
  public void CountNoVoidWithASingleTrump()
  {
    // JS 1.0 alone; AH and AD 0.7 each; no clubs, but one trump is not enough to count the void.
    HandStrength.Tricks(Hand("JS", "AH", "9H", "10H", "AD", "9D"), Suit.Spades).Should().BeApproximately(2.4, 1e-9);
  }

  [Fact]
  public void PickTheSuitTheHandIsBestAt()
  {
    HandStrength.Best(Bars, HandStrength.Tricks).Should().Be(Suit.Spades);
  }

  [Fact]
  public void GiveATieToTheFirstSuit()
  {
    HandStrength.Best(Bars, (_, _) => 1).Should().Be(Enum.GetValues<Suit>()[0]);
  }

  [Fact]
  public void CountTheLosersOfAHandPlayedAlone()
  {
    // The top three trumps held, so none can lose; 9H, 10D and KD can; four trumps out against three held, one more.
    HandStrength.TrumpLosers(Bars, Suit.Spades).Should().Be(0);
    HandStrength.Losers(Bars, Suit.Spades).Should().Be(4);
  }

  [Fact]
  public void CountNoMoreTrumpLosersThanTrumpsThatCanBeOutranked()
  {
    // The right bar, the ten and the nine: four trumps are missing above the nine, but only the ten and the nine can lose.
    HandStrength.TrumpLosers(Hand("JS", "10S", "9S", "AH", "AD", "9C"), Suit.Spades).Should().Be(2);
  }

  [Fact]
  public void CountNoExtraLoserWhenTheHandHoldsMoreTrumpsThanAreOut()
  {
    // Four trumps from the top against three out: they can all be drawn, so only 9H and 10D can lose.
    HandStrength.Losers(Hand("JS", "JC", "AS", "KS", "9H", "10D"), Suit.Spades).Should().Be(2);
  }

  [Fact]
  public void CountATrumpLoserForAMissingBar()
  {
    HandStrength.TrumpLosers(Hand("JC", "AS", "KS", "QS", "AH", "AD"), Suit.Spades).Should().Be(1);
  }
}
