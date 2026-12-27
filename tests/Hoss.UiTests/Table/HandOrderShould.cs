using Hoss.Domain;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

public sealed class HandOrderShould
{
  [Fact]
  public void PutTrumpFirstStrongestFirstWithBothBarsAndAlternateTheOtherSuitsByColour()
  {
    HandOrder.Sort(Cards("10S", "AH", "KS", "JD", "JH", "9C"), Suit.Hearts).Should()
      .Equal(Cards("JH", "JD", "AH", "9C", "KS", "10S"));
  }

  [Fact]
  public void AlternateColoursHighestFirstBeforeTrumpIsNamed()
  {
    HandOrder.Sort(Cards("9C", "AH", "10D", "KS", "QS"), trump: null).Should()
      .Equal(Cards("KS", "QS", "AH", "9C", "10D"));
  }

  [Fact]
  public void KeepTheAutomaticOrderUntilTheHandIsArranged()
  {
    HandOrder.Arrange(Cards("10S", "AH", "JH"), Suit.Hearts, order: null).Should().Equal(Cards("JH", "AH", "10S"));
  }

  [Fact]
  public void KeepThePlayersOrderWhateverTrumpIs()
  {
    foreach (var trump in new Suit?[] { null, Suit.Hearts, Suit.Spades })
      HandOrder.Arrange(Cards("10S", "AH", "JH"), trump, Cards("AH", "10S", "JH")).Should().Equal(Cards("AH", "10S", "JH"));
  }

  [Fact]
  public void CloseUpWhereACardLeftAndPutNewCardsAtTheRightEnd()
  {
    HandOrder.Arrange(Cards("KS", "JH", "AH", "9D"), Suit.Hearts, Cards("AH", "10S", "JH")).Should()
      .Equal(Cards("AH", "JH", "9D", "KS"), "10♠ has gone; 9♦ and K♠ are new, in their automatic order");
  }

  [Fact]
  public void IgnoreACardNamedTwice()
  {
    HandOrder.Arrange(Cards("KS", "JH"), null, Cards("JH", "JH", "KS")).Should().Equal(Cards("JH", "KS"));
  }

  [Theory]
  [InlineData("KS AH", null, true)]
  [InlineData("AH KS", null, false)]
  [InlineData("KS AH", Suit.Hearts, false)]   // trump first now
  [InlineData("AH 9C KS", Suit.Hearts, true)]  // the card that has gone doesn't count
  public void TellAnArrangedHandFromTheAutomaticOne(string order, Suit? trump, bool automatic)
  {
    HandOrder.IsAutomatic(Cards("KS", "AH"), trump, Cards(order.Split(' '))).Should().Be(automatic);
  }

  [Fact]
  public void CallAHandNobodyArrangedAutomatic() => HandOrder.IsAutomatic(Cards("KS", "AH"), Suit.Hearts, order: null).Should().BeTrue();

  [Theory]
  [InlineData("KS", 2, "AH JH KS")]
  [InlineData("JH", 0, "JH KS AH")]
  [InlineData("AH", 1, "KS AH JH")]
  [InlineData("KS", 9, "AH JH KS")]
  [InlineData("9D", 0, "KS AH JH")]   // not in the hand
  public void MoveACardToItsNewPlace(string card, int place, string expected)
  {
    HandOrder.Move(Cards("KS", "AH", "JH"), Card.Parse(card), place).Should().Equal(Cards(expected.Split(' ')));
  }
}
