using System.Text.RegularExpressions;
using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using Microsoft.JSInterop;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The newcomer pairing reveal at game start (issue 337): when a seated newcomer starts their first game,
/// a brief overlay announces both partnerships in their team colours ("Ana &amp; Cy vs. Ben &amp; Dee") and animates
/// each player's name chip into its seat around the table. Remembered in localStorage (hoss-pairing-reveal),
/// so returning players go straight into play.
/// </summary>
public sealed partial class PairingRevealShould : UiTest
{
  private const int Ana = 1;
  private const string StorageKey = "hoss-pairing-reveal";

  private IRenderedComponent<Game> Open(GameResponse game, int? playerId = Ana, Words? words = null)
  {
    Api.Game = game;
    Navigation.NavigateTo(playerId is { } id ? $"/games/{Code}/play?playerId={id}" : $"/games/{Code}/play");
    var cut = Render<Game>(p =>
    {
      p.Add(g => g.GameId, Code);
      if (words is not null)
        p.AddCascadingValue(words);
    });
    cut.WaitForAssertion(() => cut.Find("[data-testid=table]"));
    return cut;
  }

  private void SeenOnThisDevice() =>
    JSInterop.Setup<string?>("localStorage.getItem", StorageKey).SetResult("shown");

  private bool Remembered() =>
    JSInterop.Invocations["localStorage.setItem"].Any(i => Equals(i.Arguments[0], StorageKey));

  [Fact]
  public void ShowThePairingRevealToANewcomerAtGameStart()
  {
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 0));

    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));
    var reveal = cut.Find("[data-testid=pairing-reveal]");
    reveal.GetAttribute("role").Should().Be("status");
    reveal.GetAttribute("aria-live").Should().Be("polite");

    var us = cut.Find("[data-testid=pairing-team-us]");
    TextOf(us).Should().Contain("Ana").And.Contain("Cy");
    us.QuerySelectorAll(".team-marker.us").Should().NotBeEmpty();

    var them = cut.Find("[data-testid=pairing-team-them]");
    TextOf(them).Should().Contain("Ben").And.Contain("Dee");
    them.QuerySelectorAll(".team-marker.them").Should().NotBeEmpty();

    TextOf(cut.Find("[data-testid=pairing-vs]")).Should().Be("vs.");

    // Each player's name chip targets its exact seat spot around the table.
    TextOf(cut.Find("[data-testid=pairing-chip-bottom]")).Should().Contain("Ana");
    cut.Find("[data-testid=pairing-chip-bottom]").GetAttribute("data-seat-spot").Should().Be("bottom");
    TextOf(cut.Find("[data-testid=pairing-chip-top]")).Should().Contain("Cy");
    cut.Find("[data-testid=pairing-chip-top]").GetAttribute("data-seat-spot").Should().Be("top");
    TextOf(cut.Find("[data-testid=pairing-chip-left]")).Should().Contain("Ben");
    cut.Find("[data-testid=pairing-chip-left]").GetAttribute("data-seat-spot").Should().Be("left");
    TextOf(cut.Find("[data-testid=pairing-chip-right]")).Should().Contain("Dee");
    cut.Find("[data-testid=pairing-chip-right]").GetAttribute("data-seat-spot").Should().Be("right");

    cut.WaitForAssertion(() => Remembered().Should().BeTrue("newcomer pairing reveal is remembered once per device"));
  }

  [Fact]
  public void ShowThePairingRevealWhenArrivingFromLobbyOrHomeEvenIfBotsAlreadyDealt()
  {
    Session.MarkJustStarted(Code);

    var cut = Open(Dealt(GameStage.Bidding, dealer: 1, current: 2, "JH", "JD", "AH", "KS", "10S", "9C"));

    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));
    Session.ConsumeJustStarted(Code).Should().BeFalse("the just-started flag is consumed once");
  }

  [Fact]
  public void NeverShowThePairingRevealToAReturningPlayer()
  {
    SeenOnThisDevice();

    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 0));

    cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty();
    Remembered().Should().BeFalse();
  }

  [Fact]
  public void NeverShowThePairingRevealWhenStorageIsUnavailable()
  {
    JSInterop.Setup<string?>("localStorage.getItem", StorageKey).SetException(new JSException("no storage"));

    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 0));

    cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty();
  }

  [Fact]
  public void NeverShowThePairingRevealMidGameOrForASpectator()
  {
    var midGame = Open(AnasTurnToFollowSpades());
    midGame.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty();

    var spectator = Open(Dealt(GameStage.ReadyToDeal, dealer: 0), playerId: null);
    spectator.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty();
  }

  [Fact]
  public void KeepDealAndTableControlsAvailableDuringTheReveal()
  {
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 0));

    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));
    var deal = cut.Find("[data-testid=deal]");
    deal.HasAttribute("disabled").Should().BeFalse("the reveal never blocks dealing or play");
  }

  [Fact]
  public void DismissThePairingRevealAfterItsAnimationFinishes()
  {
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 0));
    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));

    // Once the JS reveal finishes (or the fallback timer elapses), the overlay unmounts cleanly.
    Clock.Advance(TimeSpan.FromSeconds(5));
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty());
  }

  [Fact]
  public void RenderSpanishPairingWordsWhenLanguageIsSpanish()
  {
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 0), words: Words.Spanish);

    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));
    var reveal = cut.Find("[data-testid=pairing-reveal]");
    TextOf(reveal).Should().Contain("Equipos").And.Contain(" y ").And.Contain("vs.");
  }

  [Fact]
  public void DismissImmediatelyWhenBrowserAnimationReportsDone()
  {
    var module = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-pairing-reveal.js");
    module.Setup<string?>("play", _ => true).SetResult("done");
    module.SetupVoid("stop").SetVoidResult();

    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 0));

    cut.WaitForAssertion(() => Remembered().Should().BeTrue());
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty());
  }

  [Fact]
  public void FallBackToTimerWhenJsModuleFailsAndIgnoreStorageWriteErrors()
  {
    JSInterop.SetupVoid("localStorage.setItem", i => Equals(i.Arguments[0], StorageKey)).SetException(new JSException("full"));
    var module = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-pairing-reveal.js");
    module.Setup<string?>("play", _ => true).SetException(new JSException("offline"));
    module.SetupVoid("stop").SetException(new JSException("gone"));

    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 0));

    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));
    Clock.Advance(TimeSpan.FromSeconds(5));
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty());
  }

  [Fact]
  public void FollowThemeTokensAndReducedMotionInStyles()
  {
    var cssPath = Path.Combine(RepositoryRoot(), "src", "Hoss.Ui", "Components", "PairingReveal", "PairingReveal.razor.css");
    File.Exists(cssPath).Should().BeTrue("PairingReveal has scoped styles");

    var css = File.ReadAllText(cssPath);
    css.Should().Contain("--hoss-team-us").And.Contain("--hoss-team-them");
    css.Should().Contain("--hoss-motion-");
    css.Should().Contain("@media (prefers-reduced-motion: reduce)");
    HexColour().IsMatch(css).Should().BeFalse("no hard-coded hex colours or #issue numbers in CSS");
    LiteralTime().IsMatch(css).Should().BeFalse("every duration and delay comes from --hoss-motion-* tokens");
  }

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }

  [GeneratedRegex("#[0-9a-fA-F]{3,8}")]
  private static partial Regex HexColour();

  [GeneratedRegex(@"(?<!w)d+(?:.d+)?m?s")]
  private static partial Regex LiteralTime();
}
