using System.Text.RegularExpressions;
using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.Ui.Text;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The pairing reveal at game start (issue 337): when a seated player starts a game, new or returning,
/// a brief overlay announces both partnerships in their team colours ("Ana &amp; Cy vs. Ben &amp; Dee") and animates
/// each player's name chip into its seat around the table. Nothing is remembered on the device, so it plays
/// at the start of every game.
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
  public void ShowThePairingRevealToASeatedPlayerAtGameStart()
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

    Remembered().Should().BeFalse("the pairing reveal is not remembered on the device");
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
  public void ShowThePairingRevealToAReturningPlayerToo()
  {
    SeenOnThisDevice();   // a device that saw the reveal in an earlier version

    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 0));

    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));
  }

  [Fact]
  public void ShowThePairingRevealWhenStorageIsUnavailable()
  {
    JSInterop.Setup<string?>("localStorage.getItem", StorageKey).SetException(new JSException("no storage"));

    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 0));

    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));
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
  public void HoldTheDealButtonBackUntilThePairingRevealIsOver()
  {
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 0));

    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));
    cut.FindAll("[data-testid=deal]").Should().BeEmpty("the table's actions wait for the pairing reveal");

    Clock.Advance(TimeSpan.FromSeconds(5));

    cut.WaitForAssertion(() => cut.Find("[data-testid=deal]").HasAttribute("disabled").Should().BeFalse());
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

    cut.WaitForAssertion(() => cut.Find("[data-testid=table]"));
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty());
  }

  [Fact]
  public void FallBackToTimerWhenJsModuleFails()
  {
    var module = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-pairing-reveal.js");
    module.Setup<string?>("play", _ => true).SetException(new JSException("offline"));
    module.SetupVoid("stop").SetException(new JSException("gone"));

    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 0));

    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));
    Clock.Advance(TimeSpan.FromSeconds(5));
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty());
  }

  private static GameResponse BiddingDealt() =>
    Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "JD", "AH", "KS", "10S", "9C") with
    {
      Players = [.. Four.Select(p => p with { Cards = 6 })],
    };

  private async Task PushAsync(IRenderedComponent<Game> cut, GameResponse next)
  {
    Api.Game = next;
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
  }

  private static int HandCards(IRenderedComponent<Game> cut) => cut.FindAll("[data-testid=hand] .playing-card").Count;

  private static int Backs(IRenderedComponent<Game> cut) => cut.FindAll("[data-testid^=card-backs-] .playing-card").Count;

  private static int DealtCards(IRenderedComponent<Game> cut) =>
    cut.FindAll("[data-testid=hand] [data-motion=dealt]").Count + cut.FindAll("[data-testid^=card-backs-] [data-motion=dealt]").Count;

  [Fact]
  public void HoldBackCardsAlreadyDealtUntilThePairingRevealIsOverThenDealThemIn()
  {
    Session.MarkJustStarted(Code);
    var cut = Open(BiddingDealt());
    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));

    HandCards(cut).Should().Be(0, "the deal waits for the pairing reveal");
    Backs(cut).Should().Be(0, "the deal waits for the pairing reveal");
    cut.FindAll("[data-testid=bidding]").Should().BeEmpty("bidding waits for the deal, which waits for the reveal");

    Clock.Advance(TimeSpan.FromSeconds(5));

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty());
    cut.WaitForAssertion(() => HandCards(cut).Should().Be(6));
    Backs(cut).Should().Be(18);
    DealtCards(cut).Should().Be(24, "once the reveal is over the cards are dealt in with the deal animation");
  }

  [Fact]
  public async Task HoldBackADealMadeWhileThePairingRevealIsUpUntilItIsOver()
  {
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 3));
    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));

    await PushAsync(cut, BiddingDealt());

    cut.Find("[data-testid=pairing-reveal]");
    HandCards(cut).Should().Be(0, "a deal during the reveal is held back");
    Backs(cut).Should().Be(0, "a deal during the reveal is held back");
    DealtCards(cut).Should().Be(0);

    Clock.Advance(TimeSpan.FromSeconds(5));

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty());
    cut.WaitForAssertion(() => DealtCards(cut).Should().Be(24, "the held deal plays once the reveal is over"));
  }

  [Fact]
  public async Task DealTheHeldCardsInEvenWhenABotsHossEndedTheBiddingDuringThePairingReveal()
  {
    // #444: bots bid on while the reveal is up. When a Hoss ends the bidding before it is over (the dealer's partner,
    // or an opponent and then the dealer passing), the table is past bidding once the cards show: they still fly in.
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 3));
    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));

    await PushAsync(cut, BiddingDealt() with { Stage = GameStage.SelectingTrump, CurrentSeat = 1 });

    Clock.Advance(PairingRevealRule.FallbackDuration);

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty());
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=hand] [data-motion=dealt]").Count
      .Should().Be(6, "the held deal flies in even though the bidding ended while it was held"));
    DealtCards(cut).Should().Be(24, "everyone's cards fly in, the other seats' backs too");
  }

  [Fact]
  public async Task DealTheHeldCardsIntoTheSwapHandWhenTheRevealEndsDuringTheSwap()
  {
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 3));
    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));

    await PushAsync(cut, AnaHossedInHandOne());

    Clock.Advance(PairingRevealRule.FallbackDuration);

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty());
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=hand] [data-motion=dealt]").Count
      .Should().Be(6, "the swap hand is where the held deal lands when the bidding is already over"));
  }

  [Fact]
  public async Task ShowTheReleasedCardsStillWhenTheStageChangesWhileTheyFlyIn()
  {
    // The swap hand and the hand are two components: the released deal flies into the one on screen as the reveal
    // ends, and a stage change that draws the other one meanwhile shows the cards still, not flying in a second time.
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 3));
    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));
    await PushAsync(cut, BiddingDealt() with { Stage = GameStage.SelectingTrump, CurrentSeat = 0 });
    Clock.Advance(PairingRevealRule.FallbackDuration);
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=hand] [data-motion=dealt]").Count.Should().Be(6));

    await PushAsync(cut, AnaHossedInHandOne());

    cut.WaitForAssertion(() => HandCards(cut).Should().Be(6, "the swap hand shows the same six cards"));
    cut.FindAll("[data-testid=hand] [data-motion=dealt]").Should().BeEmpty("those cards already flew in once");
  }

  [Fact]
  public async Task DealTheReleasedCardsOnlyOnceThroughTrumpTheSwapAndPlay()
  {
    // Two bot moves can land inside the released deal's time: trump named, then the swap answered and play started.
    // Your cards show still once the swap hand took them, and still when the hand comes back for play; the seats'
    // backs (the same components throughout) fly in once, without being cut off or started again.
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 3));
    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));
    await PushAsync(cut, BiddingDealt() with { Stage = GameStage.SelectingTrump, CurrentSeat = 0 });
    Clock.Advance(PairingRevealRule.FallbackDuration);
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=hand] [data-motion=dealt]").Count.Should().Be(6));
    var backs = cut.FindAll("[data-testid^=card-backs-] [data-motion=dealt]").Count;
    backs.Should().BeGreaterThan(0);

    await PushAsync(cut, AnaHossedInHandOne());

    cut.WaitForAssertion(() => HandCards(cut).Should().Be(6));
    cut.FindAll("[data-testid=hand] [data-motion=dealt]").Should().BeEmpty("the swap hand shows the cards still");
    BackMotions(cut).Should().Be(Backs(cut), "the seats' backs keep flying in: they are not cut off");

    await PushAsync(cut, AnaHossedInHandOne() with { Stage = GameStage.Playing, CurrentSeat = 0, PartnerAsk = null });

    cut.WaitForAssertion(() => HandCards(cut).Should().Be(6));
    cut.FindAll("[data-testid=hand] [data-motion=dealt]").Should().BeEmpty("the cards flew in once, before the swap");
    BackMotions(cut).Should().Be(Backs(cut), "the backs are still the same flight, not a new one");

    Clock.Advance(TimeSpan.FromSeconds(5));
    await PushAsync(cut, AnaHossedInHandOne() with { Stage = GameStage.Playing, CurrentSeat = 1, PartnerAsk = null });
    cut.WaitForAssertion(() => BackMotions(cut).Should().Be(0, "once the deal has settled nothing is flying"));
  }

  private static int BackMotions(IRenderedComponent<Game> cut) => cut.FindAll("[data-testid^=card-backs-] [data-motion=dealt]").Count;

  private static GameResponse AnaHossedInHandOne() =>
    HossSwap(["JH", "JD", "AH", "KS", "10S", "9C"]) with { HandNumber = 1, Scores = new ScoresView(0, 0) };

  [Fact]
  public async Task FeelTheDealOnlyAsTheHeldCardsFlyIn()
  {
    // The deal's taps follow its cards: none while the reveal holds them back, each card's tap once they fly in.
    var feedback = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-feedback.js");
    feedback.SetupVoid("play", _ => true).SetVoidResult();
    feedback.SetupVoid("want", _ => true).SetVoidResult();
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 3));
    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));

    await PushAsync(cut, BiddingDealt());

    cut.Find("[data-testid=pairing-reveal]");
    DealTaps(feedback).Should().Be(0, "no card is on screen yet, so no card's tap");
    Taps(feedback, "turn").Should().Be(0, "Ana is first to bid, but the reveal still hides her hand");

    Clock.Advance(PairingRevealRule.FallbackDuration);

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty());
    cut.WaitForAssertion(() => DealTaps(feedback).Should().Be(6, "one tap as each of Ana's six cards lands"));
    Taps(feedback, "turn").Should().Be(1, "then her move's, once, as for a deal seen live");
  }

  private static int DealTaps(BunitJSModuleInterop feedback) => Taps(feedback, "deal");

  private static int Taps(BunitJSModuleInterop feedback, string pattern) =>
    feedback.Invocations.Where(i => i.Identifier == "play")
      .SelectMany(i => (IEnumerable<object>)i.Arguments[1]!)
      .Count(b => (string)b.GetType().GetProperty("Pattern")!.GetValue(b)! == pattern);

  [Fact]
  public void DealAtOnceWhenThePairingRevealIsDismissedEarly()
  {
    var module = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-pairing-reveal.js");
    module.Setup<string?>("play", _ => true).SetResult("dismissed");
    module.SetupVoid("stop").SetVoidResult();
    Session.MarkJustStarted(Code);

    var cut = Open(BiddingDealt());

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty());
    cut.WaitForAssertion(() => DealtCards(cut).Should().Be(24, "a tap or Escape ends the reveal and releases the deal"));
  }

  [Fact]
  public void HoldTheDealForAReturningPlayerToo()
  {
    SeenOnThisDevice();
    Session.MarkJustStarted(Code);

    var cut = Open(BiddingDealt());

    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));
    HandCards(cut).Should().Be(0, "a returning player's cards wait for the pairing reveal too");
    Backs(cut).Should().Be(0);
  }

  [Fact]
  public async Task HoldADealForAReturningPlayerUntilThePairingRevealIsOver()
  {
    SeenOnThisDevice();
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 3));
    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));

    await PushAsync(cut, BiddingDealt());

    cut.Find("[data-testid=pairing-reveal]");
    HandCards(cut).Should().Be(0, "a returning player's deal waits for the pairing reveal");

    Clock.Advance(TimeSpan.FromSeconds(5));

    cut.WaitForAssertion(() => DealtCards(cut).Should().Be(24, "the held deal plays once the reveal is over"));
  }

  [Fact]
  public void NeverHoldTheCardsForASpectator()
  {
    var cut = Open(BiddingDealt(), playerId: null);

    cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty();
    Backs(cut).Should().BeGreaterThan(0, "a spectator is not held");
  }

  [Fact]
  public async Task HideTheDealButtonWhileThePairingRevealIsUpAndShowItRightAfter()
  {
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 0));
    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));

    cut.FindAll("[data-testid=deal]").Should().BeEmpty("the dealer can't deal blind while the pairing reveal is up");

    Clock.Advance(TimeSpan.FromSeconds(5));

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty());
    cut.WaitForAssertion(() => cut.Find("[data-testid=deal]").HasAttribute("disabled").Should().BeFalse());
  }

  [Fact]
  public async Task HideTheBidPadWhileThePairingRevealIsUpAndShowItOnceTheReleasedDealHasSettled()
  {
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 3));
    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));

    // Ana (seat 0, left of dealer Dee) is to bid once the hand is dealt.
    await PushAsync(cut, Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "JD", "AH", "KS", "10S", "9C"));

    cut.Find("[data-testid=pairing-reveal]");
    cut.FindAll("[data-testid=bid-pad]").Should().BeEmpty("a seated player can't bid blind while the pairing reveal is up");

    Clock.Advance(PairingRevealRule.FallbackDuration);

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty());
    cut.FindAll("[data-testid=bid-pad]").Should().BeEmpty("the held deal lands first, then the table rests (#352)");

    Clock.Advance(StageTiming.For(Services.GetRequiredService<ThemeService>().Current).DealSettled(reducedMotion: false));
    cut.WaitForAssertion(() => cut.Find("[data-testid=bid-pad]"));
  }

  [Fact]
  public async Task HideTheSwapHandWhileThePairingRevealIsUp()
  {
    Session.MarkJustStarted(Code);
    var cut = Open(Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "JD", "AH", "KS", "10S", "9C"));
    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));

    await PushAsync(cut, HossSwap(["JH", "JD", "AH", "KS", "10S", "9C"]));

    cut.Find("[data-testid=pairing-reveal]");
    HandCards(cut).Should().Be(0, "the swap hand waits for the pairing reveal too");
  }

  [Fact]
  public void HoldTheDealButtonBackForAReturningPlayerToo()
  {
    SeenOnThisDevice();

    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 0));

    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));
    cut.FindAll("[data-testid=deal]").Should().BeEmpty("a returning player's table actions wait for the pairing reveal too");

    Clock.Advance(TimeSpan.FromSeconds(5));

    cut.WaitForAssertion(() => cut.Find("[data-testid=deal]"));
  }

  [Fact]
  public void FollowThemeTokensAndReducedMotionInStyles()
  {
    var cssPath = Path.Join(RepositoryRoot(), "src", "Hoss.Ui", "Components", "PairingReveal", "PairingReveal.razor.css");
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
      if (File.Exists(Path.Join(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }

  [GeneratedRegex("#[0-9a-fA-F]{3,8}")]
  private static partial Regex HexColour();

  [GeneratedRegex(@"(?<!w)d+(?:.d+)?m?s")]
  private static partial Regex LiteralTime();
}
