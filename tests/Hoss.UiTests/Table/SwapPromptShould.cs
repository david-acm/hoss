using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// What the Hoss swap asks for and which card it suggests: Ana (seat 0) went Hoss with spades trump, Cy (seat 2) sits out.
/// The panel's words are ExchangeShould's.
/// </summary>
public sealed class SwapPromptShould
{
  private const int Ana = 1, Cy = 3;

  private static readonly PartnerAsk BestSpade = new(PartnerCardRequest.BestOf, Suit.Spades);

  [Fact]
  public void SuggestTheBestCardOfTheSuitAskedCountingTheLeftBar()
  {
    var swap = TableView.For(HossSwap(["AS", "9S", "JC", "AH"], BestSpade), Cy).Swap;

    swap.SuggestedGift.Should().Be(Card.Parse("JC"), "with spades trump the J♣ is the left bar, a spade");
    swap.AskTag.Should().Be("BEST ♠︎");
  }

  [Fact]
  public void SuggestTheStrongestCardForYourBestCard()
  {
    var swap = TableView.For(HossSwap(["AH", "10S", "KD"], new PartnerAsk(PartnerCardRequest.BestCard, null)), Cy).Swap;

    swap.SuggestedGift.Should().Be(Card.Parse("10S"), "any trump beats any other card");
    swap.AskTag.Should().Be("BEST CARD");
  }

  [Fact]
  public void AskForTheBestTrumpByDefault() =>
    TableView.For(HossSwap(["JS", "9D"]), Ana).Swap.DefaultAsk.Should().Be(BestSpade);

  [Fact]
  public void SuggestNothingWhenThePartnerHasNoneOfTheSuitAsked() =>
    TableView.For(HossSwap(["AH", "KD"], BestSpade), Cy).Swap.SuggestedGift.Should().BeNull();
}
