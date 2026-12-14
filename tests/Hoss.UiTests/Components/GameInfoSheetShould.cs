using Hoss.Features.GetGame;
using Hoss.Ui.Components;
using Hoss.Ui.Table;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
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
  public void SwitchGuidedModeOnAndOff()
  {
    var cut = Sheet();

    cut.Find("[data-testid=switch-guided]").Click();

    Settings.Guided.Should().BeTrue();
    cut.Find("[data-testid=switch-guided]").GetAttribute("aria-checked").Should().Be("true");
  }

  [Fact]
  public void SwitchSoundOffFromOn()
  {
    var cut = Sheet();
    cut.Find("[data-testid=switch-sound]").GetAttribute("aria-checked").Should().Be("true", "sound is on until the player turns it off");

    cut.Find("[data-testid=switch-sound]").Click();

    Settings.Sound.Should().BeFalse();
    cut.Find("[data-testid=switch-sound]").GetAttribute("aria-checked").Should().Be("false");
  }

  [Fact]
  public void SwitchVibrationOffNextToSound()
  {
    var cut = Sheet();
    var vibration = cut.Find("[data-testid=switch-vibration]");
    vibration.GetAttribute("role").Should().Be("switch");
    vibration.GetAttribute("aria-checked").Should().Be("true");
    vibration.PreviousElementSibling!.GetAttribute("data-testid").Should().Be("switch-sound");

    vibration.Click();

    Settings.Vibration.Should().BeFalse();
    Settings.Sound.Should().BeTrue("sound is its own switch");
    cut.Find("[data-testid=switch-vibration]").GetAttribute("aria-checked").Should().Be("false");
  }

  [Fact]
  public void KeepVibrationOffWhenTheSheetOpensAgain()
  {
    Sheet().Find("[data-testid=switch-vibration]").Click();

    Sheet().Find("[data-testid=switch-vibration]").GetAttribute("aria-checked").Should().Be("false");
  }

  [Fact]
  public void SwitchTheTheme()
  {
    var cut = Sheet();
    cut.Find("[data-testid=theme-wood]").GetAttribute("aria-checked").Should().Be("true");

    cut.Find("[data-testid=theme-neon]").Click();

    Services.GetRequiredService<ThemeService>().Current.Should().BeSameAs(HossThemes.Neon);
    cut.Find("[data-testid=theme-neon]").GetAttribute("aria-checked").Should().Be("true");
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
  public void LeaveTheGameForTheLandingPageWhenWatching()
  {
    Render<GameInfoSheet>(p => p.Add(s => s.Open, true).Add(s => s.View, TableView.For(AnasTurnToFollowSpades(), null)))
      .Find("[data-testid=leave-game]").Click();

    Navigation.Uri.Should().Be("http://localhost/");
  }

  [Fact]
  public void AskBeforeAPlayerLeavesTheGame()
  {
    Navigation.NavigateTo($"/games/{Code}/play?playerId=1");
    var left = 0;
    var cut = Render<GameInfoSheet>(p => p.Add(s => s.Open, true).Add(s => s.View, TableView.For(AnasTurnToFollowSpades(), 1))
      .Add(s => s.OnLeave, () => left++));

    cut.Find("[data-testid=leave-game]").Click();

    TextOf(cut.Find("[data-testid=leave-confirm-text]")).Should()
      .Be("Leave the game? A player at the table can give your seat to a bot; you can come back from the home page.");
    left.Should().Be(0);
    Navigation.Uri.Should().EndWith($"/games/{Code}/play?playerId=1");
  }

  [Fact]
  public void LeaveOnlyOnceThePlayerConfirms()
  {
    var left = 0;
    var cut = Render<GameInfoSheet>(p => p.Add(s => s.Open, true).Add(s => s.View, TableView.For(AnasTurnToFollowSpades(), 1))
      .Add(s => s.OnLeave, () => left++));

    cut.Find("[data-testid=leave-game]").Click();
    cut.Find("[data-testid=leave-confirm]").Click();

    left.Should().Be(1);
  }

  [Fact]
  public void StayAtTheTableWhenThePlayerThinksBetterOfIt()
  {
    var left = 0;
    var cut = Render<GameInfoSheet>(p => p.Add(s => s.Open, true).Add(s => s.View, TableView.For(AnasTurnToFollowSpades(), 1))
      .Add(s => s.OnLeave, () => left++));

    cut.Find("[data-testid=leave-game]").Click();
    cut.Find("[data-testid=leave-cancel]").Click();

    cut.FindAll("[data-testid=leave-confirm]").Should().BeEmpty();
    left.Should().Be(0);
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
}
