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
}
