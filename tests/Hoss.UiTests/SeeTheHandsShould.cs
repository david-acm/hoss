using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>SEE THE HANDS (flag SeeTheHands): a quiet link under the hand summary opens the scored hand as it was dealt, beside the summary.</summary>
public sealed class SeeTheHandsShould : UiTest
{
  private const int Ana = 1;

  private void FlagOn() => Flags.Set(new Dictionary<string, bool> { [HossFeatures.SeeTheHands] = true });

  private IRenderedComponent<Game> Open(GameResponse game)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=hand-summary]").Should().NotBeNull());
    return cut;
  }

  [Fact]
  public void OfferAQuietLinkUnderTheSummary()
  {
    FlagOn();

    var cut = Open(SeeTheHands());

    var link = cut.Find("[data-testid=see-hands]");
    link.TextContent.Should().Be("SEE THE HANDS");
    link.ClassList.Should().Contain("quiet");
    cut.FindAll("[data-testid=deal-sheet]").Should().BeEmpty("the hands open only from the link");
  }

  [Fact]
  public void ShowEverySeatAsDealtOutsideTheSummary()
  {
    FlagOn();
    var cut = Open(SeeTheHands());

    cut.Find("[data-testid=see-hands]").Click();

    var sheet = cut.Find("[data-testid=deal-sheet]");
    sheet.QuerySelectorAll("[data-testid=deal-row]").Should().HaveCount(4);
    sheet.QuerySelectorAll("[data-testid^=card-]").Should().HaveCount(24);
    cut.Find("[data-testid=deal-title]").TextContent.Should().Be("HAND 9 AS DEALT");
    var mine = sheet.QuerySelectorAll("[data-testid=deal-row]")[0];
    mine.QuerySelector(".name")!.TextContent.Should().Be("You");
    mine.QuerySelectorAll(".tag").Select(t => t.TextContent).Should().Equal("BID 4");
    cut.Find("[data-testid=hand-summary]").QuerySelectorAll("[data-testid^=card-]").Should().BeEmpty("never content inside the summary");
  }

  [Fact]
  public void ShowTheSwapOfAHossHand()
  {
    FlagOn();
    var game = SeeTheHands(lone: 0);
    var cut = Open(game with
    {
      LastDeal = game.LastDeal! with { Swap = new SwapView(0, 2, new PartnerAsk(PartnerCardRequest.BestCard, null), Card.Parse("AC")) },
    });

    cut.Find("[data-testid=see-hands]").Click();

    cut.Find("[data-testid=deal-swap]").TextContent.Should().Be($"You asked Cy for the best card · got A{Hoss.Ui.Table.CardText.Symbol(Suit.Clubs)}");
  }

  [Fact]
  public void GoBackToTheSummaryOnClose()
  {
    FlagOn();
    var cut = Open(SeeTheHands());
    cut.Find("[data-testid=see-hands]").Click();

    cut.Find("[data-testid=deal-close]").Click();

    cut.FindAll("[data-testid=deal-sheet]").Should().BeEmpty();
    cut.Find("[data-testid=hand-summary]").Should().NotBeNull();
  }

  [Fact]
  public void GoBackToTheSummaryOnEscape()
  {
    FlagOn();
    var cut = Open(SeeTheHands());
    cut.Find("[data-testid=see-hands]").Click();

    cut.Find("[data-testid=deal-sheet]").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });

    cut.FindAll("[data-testid=deal-sheet]").Should().BeEmpty();
  }

  [Fact]
  public void LookAsTodayWithTheFlagOff()
  {
    var cut = Open(SeeTheHands());

    cut.FindAll("[data-testid=see-hands]").Should().BeEmpty();
  }

  [Fact]
  public void OfferNothingWhenTheServerKeptNoDeal()
  {
    FlagOn();

    var cut = Open(Scored());

    cut.FindAll("[data-testid=see-hands]").Should().BeEmpty();
  }
}
