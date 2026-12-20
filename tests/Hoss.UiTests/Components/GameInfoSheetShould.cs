using Hoss.Features.GetGame;
using Hoss.Ui.Components;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Components;

public sealed class GameInfoSheetShould : UiTest
{
  private int _closed;

  private IRenderedComponent<GameInfoSheet> Sheet(GameResponse? game = null, bool open = true) => Render<GameInfoSheet>(p => p
    .Add(s => s.Open, open)
    .Add(s => s.View, TableView.For(game ?? AnasTurnToFollowSpades(), 1))
    .Add(s => s.OnClose, () => _closed++));

  [Fact]
  public void NotRepeatTheTricksCaptionInTheTricksLine()
  {
    TextOf(Sheet().Find("[data-testid=tricks-line]")).Replace(" ", "").Should().Be("US0·THEM1·NEED4");
  }

  [Fact]
  public void StayOutOfTheWayWhileClosed()
  {
    Sheet(open: false).Markup.Trim().Should().BeEmpty();
  }

  [Fact]
  public void OpenAsADialogWithAFilledCloseButton()
  {
    var cut = Sheet();

    cut.Find("[data-testid=game-info-sheet]").GetAttribute("role").Should().Be("dialog");
    cut.Find("[data-testid=close-game-info]").GetAttribute("aria-label").Should().Be("Close game info");
  }

  [Fact]
  public void ShowTheScoreWithPartners()
  {
    var score = TextOf(Sheet().Find("[data-testid=sheet-score]"));

    score.Should().Contain("US · Ana & Cy 18").And.Contain("THEM · Ben & Dee 24");
  }

  [Fact]
  public void ShowTheHandDealerTrumpAndTrick()
  {
    var cut = Sheet();

    cut.Find("[data-testid=sheet-hand]").TextContent.Should().Be("9");
    cut.Find("[data-testid=sheet-dealer]").TextContent.Should().Be("Dee");
    cut.Find("[data-testid=sheet-trump]").TextContent.Should().Be("Hearts");
    cut.Find("[data-testid=sheet-trick]").TextContent.Should().Be("2 of 6");
  }

  [Fact]
  public void ListTheBidsInOrderAndWhoNeedsHowMany()
  {
    var bids = TextOf(Sheet().Find("[data-testid=sheet-bids]"));

    bids.Should().Contain("BIDS · YOU → BEN → CY → DEE")
      .And.Contain("Ben 2 · Cy pass · Dee 3 · You 4 (high)")
      .And.Contain("You and Cy need 4 tricks.");
  }

  [Fact]
  public void ShowTheLastTrickWithTheWinnerRinged()
  {
    var last = Sheet().Find("[data-testid=sheet-last-trick]");

    last.QuerySelectorAll("[data-testid^=card-]").Select(c => c.GetAttribute("data-testid")).Should()
      .Equal("card-AC", "card-10C", "card-KC", "card-9C");
    last.QuerySelector("[data-testid=card-AC]")!.ClassList.Should().Contain("winning");
    TextOf(last).Should().Contain("BEN").And.Contain("YOU");
  }

  [Fact]
  public void LeaveTheSwitchesAndTheThemeToTheSettingsSheet()
  {
    // One place for them: the gear in the top-right corner (Layout/CornerBar) opens Components/SettingsSheet.
    var cut = Sheet();

    cut.FindAll("[role=switch]").Should().BeEmpty();
    cut.FindAll("[data-testid^=switch-], [data-testid^=theme-]").Should().BeEmpty();
  }

  [Fact]
  public void ExplainHowHossWorksOnlyWhenAsked()
  {
    var cut = Sheet();
    cut.FindAll("[data-testid=rules]").Should().BeEmpty();

    cut.Find("[data-testid=how-hoss-works]").Click();

    cut.Find("[data-testid=rules]").TextContent.Should().Contain("right bar");
  }

  [Fact]
  public void CloseFromTheButtonOrTheScrim()
  {
    var cut = Sheet();

    cut.Find("[data-testid=close-game-info]").Click();
    cut.Find("[data-testid=sheet-scrim]").Click();

    _closed.Should().Be(2);
  }

  [Fact]
  public void LeaveTheLeavingToTheTablesOwnButton()
  {
    // Leaving has its own button beside the ⓘ (ScoreBar): one place for it, not a second one in the sheet.
    var cut = Sheet();

    cut.FindAll("[data-testid=leave-game]").Should().BeEmpty();
    cut.FindAll("[data-testid=leave-confirm]").Should().BeEmpty();
  }

  [Fact]
  public void LinkToThePrivacyPolicyAndSupportInANewTabSoTheTableStaysOpen()
  {
    var links = Sheet().Find("[data-testid=sheet-legal-links]");

    foreach (var href in new[] { "/privacy", "/support" })
    {
      var link = links.QuerySelector($"a[href='{href}']")!;
      link.GetAttribute("target").Should().Be("_blank");
      link.GetAttribute("rel").Should().Contain("noopener");
    }
  }

  /// <summary>The ⓘ keeps the focus when clicked: the sheet takes it once open (so Escape reaches it), once only.</summary>
  [Fact]
  public void TakeTheFocusOnceWhenItOpens()
  {
    var cut = Sheet();
    cut.Render();

    JSInterop.VerifyFocusAsyncInvoke(calledTimes: 1);
    cut.Render(p => p.Add(s => s.Open, false));
    cut.Render(p => p.Add(s => s.Open, true));
    JSInterop.VerifyFocusAsyncInvoke(calledTimes: 2);
  }
}
