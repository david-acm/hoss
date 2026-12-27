using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.Ui.Text;
using Hoss.Ui.WhatsNew;
using Hoss.UiTests.Harness;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.WhatsNew;

/// <summary>
/// What's new: the players' release notes built into the app, offered by a quiet link at the landing page's foot and a
/// row in the game info sheet, and once by a "New since you last played" card on the landing page while this device has
/// not seen the newest ones. Showing the notes, or dismissing the card, remembers them (one localStorage value).
/// </summary>
public sealed class WhatsNewShould : UiTest
{
  private const string Swap = "2026-12-14-swap-asks-trump", Brass = "2026-12-14-brass-buttons", Leave = "2026-12-13-leave-button";
  private const string HardBots = "2026-12-15-hard-bots";

  public WhatsNewShould() => Services.AddSingleton(new ReleaseNotes(
  [
    new(Leave, new DateOnly(2026, 12, 13), "Leave from the table", "players", ["Leaving has its own button beside the info button."]),
    new(Brass, new DateOnly(2026, 12, 14), "Polished brass", "players", ["The wooden table now has polished brass.", "Neon is unchanged."]),
    new(Swap, new DateOnly(2026, 12, 14), "Swapping asks for trump", "players", ["The swap asks your partner for their best trump."]),
    new("2026-12-14-testers-only", new DateOnly(2026, 12, 14), "Check the swap", "testers", ["Testers only."]),
    new(HardBots, new DateOnly(2026, 12, 15), "Hard bots", "players", ["There is a new bot level, Hard."], HossFeatures.HardBot),
  ]));

  private void HardBot(bool on) => Flags.Set(new Dictionary<string, bool> { [HossFeatures.HardBot] = on });

  private void Seen(string stored) =>
    JSInterop.Setup<string?>("localStorage.getItem", WhatsNewMemory.StorageKey).SetResult(stored);

  private IEnumerable<string?> Remembered() =>
    JSInterop.Invocations["localStorage.setItem"]
      .Where(i => (string?)i.Arguments[0] == WhatsNewMemory.StorageKey)
      .Select(i => (string?)i.Arguments[1]);

  private IRenderedComponent<Home> LandingWithTheCard()
  {
    var cut = Render<Home>();
    cut.WaitForAssertion(() => cut.Find("[data-testid=whats-new-card]"));
    return cut;
  }

  // The card on the landing page

  [Fact]
  public void ShowTheNewestNoteOnTheLandingPageOfADeviceThatHasSeenNone()
  {
    var cut = LandingWithTheCard();

    TextOf(cut.Find("[data-testid=whats-new-card]")).Should().StartWith("NEW SINCE YOU LAST PLAYED");
    TextOf(cut.Find("[data-testid=whats-new-headline]")).Should().Be("Swapping asks for trump · and 2 more");
  }

  [Fact]
  public void TakeTheFansPlaceSoTheLandingPageStaysTheSameHeight()
  {
    var cut = LandingWithTheCard();

    cut.FindAll(".fan").Should().BeEmpty();
  }

  [Fact]
  public void ShowOnlyTheNotesNewerThanTheLastOnesSeen()
  {
    Seen(Leave);

    var cut = LandingWithTheCard();

    TextOf(cut.Find("[data-testid=whats-new-headline]")).Should().Be("Swapping asks for trump · and 1 more");
  }

  [Fact]
  public void NameASingleNewNoteAlone()
  {
    Seen(Swap);

    var cut = LandingWithTheCard();

    TextOf(cut.Find("[data-testid=whats-new-headline]")).Should().Be("Polished brass");
  }

  [Fact]
  public void KeepTheCardAwayOnceTheNewestNotesWereSeen()
  {
    Seen($"{Swap} {Brass}");

    var cut = Render<Home>();

    cut.WaitForAssertion(() => JSInterop.Invocations["localStorage.getItem"].Should().Contain(i => (string?)i.Arguments[0] == WhatsNewMemory.StorageKey));
    cut.FindAll("[data-testid=whats-new-card]").Should().BeEmpty();
    cut.FindAll(".fan").Should().NotBeEmpty();
  }

  [Fact]
  public void KeepTheCardAwayWhenTheDeviceCannotRememberHavingSeenIt()
  {
    JSInterop.Setup<string?>("localStorage.getItem", WhatsNewMemory.StorageKey).SetException(new JSException("no storage"));

    var cut = Render<Home>();

    cut.FindAll("[data-testid=whats-new-card]").Should().BeEmpty();
  }

  [Fact]
  public void LeaveTheLandingPageAsItWasWithoutNotes()
  {
    Services.AddSingleton(new ReleaseNotes([]));

    var cut = Render<Home>();

    cut.FindAll("[data-testid=whats-new-card]").Should().BeEmpty();
    cut.FindAll("[data-testid=whats-new-link]").Should().BeEmpty();
  }

  [Fact]
  public void LeaveTheCardOutWhileTheWayBackToAGameIsOffered()
  {
    JSInterop.Setup<string?>("localStorage.getItem", SeatMemory.StorageKey)
      .SetResult(System.Text.Json.JsonSerializer.Serialize(new RememberedSeat(Code, 1, "Ana"), System.Text.Json.JsonSerializerOptions.Web));
    Api.Game = AnasTurnToFollowSpades();

    var cut = Render<Home>();

    cut.WaitForAssertion(() => cut.Find("[data-testid=resume-strip]"));
    cut.FindAll("[data-testid=whats-new-card]").Should().BeEmpty();
    cut.Find("[data-testid=whats-new-link]");   // still a tap away
  }

  [Fact]
  public void DismissTheCardAndRememberTheNewestDaysNotes()
  {
    var cut = LandingWithTheCard();

    cut.Find("[data-testid=whats-new-dismiss]").Click();

    cut.FindAll("[data-testid=whats-new-card]").Should().BeEmpty();
    cut.FindAll("[data-testid=whats-new-sheet]").Should().BeEmpty();
    cut.WaitForAssertion(() => Remembered().Should().Equal($"{Swap} {Brass}"));
  }

  [Fact]
  public void GiveTheCardsDismissButtonAName()
  {
    LandingWithTheCard().Find("[data-testid=whats-new-dismiss]").GetAttribute("aria-label").Should().Be("Dismiss what's new");
  }

  [Fact]
  public void OpenWhatsNewFromTheCardAndNotOfferItAgain()
  {
    var cut = LandingWithTheCard();

    cut.Find("[data-testid=whats-new-open]").Click();

    cut.Find("[data-testid=whats-new-sheet]");
    cut.FindAll("[data-testid=whats-new-card]").Should().BeEmpty();
    cut.WaitForAssertion(() => Remembered().Should().Equal($"{Swap} {Brass}"));

    cut.Find("[data-testid=whats-new-close]").Click();

    cut.FindAll("[data-testid=whats-new-sheet]").Should().BeEmpty();
    cut.FindAll("[data-testid=whats-new-card]").Should().BeEmpty();
  }

  [Fact]
  public void OpenWhatsNewFromTheFootWhileTheCardIsUpAndNotOfferTheCardAgain()
  {
    var cut = LandingWithTheCard();

    cut.Find("[data-testid=whats-new-link]").Click();

    cut.Find("[data-testid=whats-new-sheet]");
    cut.FindAll("[data-testid=whats-new-card]").Should().BeEmpty();

    cut.Find("[data-testid=whats-new-close]").Click();

    cut.FindAll("[data-testid=whats-new-sheet]").Should().BeEmpty();
    cut.FindAll("[data-testid=whats-new-card]").Should().BeEmpty();
  }

  [Fact]
  public void PutTheFanBackOnceTheCardIsDismissed()
  {
    var cut = LandingWithTheCard();
    cut.FindAll(".landing.news-shown").Should().ContainSingle("a short phone makes room for the card by it");

    cut.Find("[data-testid=whats-new-dismiss]").Click();

    cut.FindAll(".fan").Should().ContainSingle();
    cut.FindAll(".landing.news-shown").Should().BeEmpty();
  }

  [Fact]
  public void LeaveTheCardOutForTheRestOfTheVisitOnceTheWayBackIsForgotten()
  {
    JSInterop.Setup<string?>("localStorage.getItem", SeatMemory.StorageKey)
      .SetResult(System.Text.Json.JsonSerializer.Serialize(new RememberedSeat(Code, 1, "Ana"), System.Text.Json.JsonSerializerOptions.Web));
    Api.Game = AnasTurnToFollowSpades();
    var cut = Render<Home>();
    cut.WaitForAssertion(() => cut.Find("[data-testid=resume-strip]"));

    cut.Find("[data-testid=forget-game]").Click();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=resume-strip]").Should().BeEmpty());
    cut.FindAll("[data-testid=whats-new-card]").Should().BeEmpty();
    JSInterop.Invocations["localStorage.getItem"].Should().NotContain(i => (string?)i.Arguments[0] == WhatsNewMemory.StorageKey);
  }

  // The sheet

  [Fact]
  public void OpenWhatsNewFromTheQuietLinkAtTheFoot()
  {
    Seen($"{Swap} {Brass}");
    var cut = Render<Home>();

    TextOf(cut.Find("[data-testid=whats-new-link]")).Should().Be("What's new");
    cut.Find("[data-testid=whats-new-link]").Click();

    var sheet = cut.Find("[data-testid=whats-new-sheet]");
    sheet.GetAttribute("role").Should().Be("dialog");
    TextOf(sheet.QuerySelector("h2")!).Should().Be("WHAT'S NEW");
  }

  [Fact]
  public void ListThePlayersNotesNewestFirstWithTheirDayTitleAndWords()
  {
    var cut = Render<Home>();
    cut.Find("[data-testid=whats-new-link]").Click();

    var notes = cut.FindAll("[data-testid=whats-new-note]");
    notes.Select(n => n.GetAttribute("data-id")).Should().Equal(Swap, Brass, Leave);
    TextOf(notes[1].QuerySelector("[data-testid=note-date]")!).Should().Be("December 14, 2026");
    TextOf(notes[1].QuerySelector("[data-testid=note-title]")!).Should().Be("Polished brass");
    notes[1].QuerySelectorAll("[data-testid=note-body] p").Select(TextOf).Should().Equal("The wooden table now has polished brass.", "Neon is unchanged.");
  }

  [Fact]
  public void TagTheNotesThisDeviceHadNotSeenAsNew()
  {
    Seen(Leave);
    var cut = Render<Home>();
    cut.WaitForAssertion(() => cut.Find("[data-testid=whats-new-card]"));

    cut.Find("[data-testid=whats-new-open]").Click();

    cut.FindAll("[data-testid=whats-new-note]")
      .Select(n => (n.GetAttribute("data-id"), n.QuerySelector("[data-testid=note-new]") is not null))
      .Should().Equal((Swap, true), (Brass, true), (Leave, false));
  }

  [Theory]
  [InlineData("close")]
  [InlineData("scrim")]
  [InlineData("escape")]
  public void CloseTheSheet(string how)
  {
    var cut = Render<Home>();
    cut.Find("[data-testid=whats-new-link]").Click();

    switch (how)
    {
      case "close": cut.Find("[data-testid=whats-new-close]").Click(); break;
      case "scrim": cut.Find("[data-testid=whats-new-scrim]").Click(); break;
      default: cut.Find("[data-testid=whats-new-sheet]").KeyDown(new KeyboardEventArgs { Key = "Escape" }); break;
    }

    cut.FindAll("[data-testid=whats-new-sheet]").Should().BeEmpty();
  }

  // A note behind a feature flag: shown only while the flag is on

  [Fact]
  public void LeaveANoteWhoseFlagIsOffOutOfTheList()
  {
    var cut = Render<Home>();
    cut.Find("[data-testid=whats-new-link]").Click();

    cut.FindAll("[data-testid=whats-new-note]").Select(n => n.GetAttribute("data-id")).Should().Equal(Swap, Brass, Leave);
  }

  [Fact]
  public void ListANoteWhoseFlagIsOn()
  {
    HardBot(true);
    var cut = Render<Home>();
    cut.Find("[data-testid=whats-new-link]").Click();

    cut.FindAll("[data-testid=whats-new-note]").Select(n => n.GetAttribute("data-id")).Should().Equal(HardBots, Swap, Brass, Leave);
  }

  [Fact]
  public void ListANoteOnceItsFlagIsSwitchedOnWhileTheListIsOpen()
  {
    var cut = Render<Home>();
    cut.Find("[data-testid=whats-new-link]").Click();

    HardBot(true);

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=whats-new-note]").Select(n => n.GetAttribute("data-id")).Should().Equal(HardBots, Swap, Brass, Leave));
  }

  [Fact]
  public void NotOfferTheCardForANoteWhoseFlagIsOff()
  {
    Seen($"{Swap} {Brass}");

    var cut = Render<Home>();

    cut.WaitForAssertion(() => JSInterop.Invocations["localStorage.getItem"].Should().Contain(i => (string?)i.Arguments[0] == WhatsNewMemory.StorageKey));
    cut.FindAll("[data-testid=whats-new-card]").Should().BeEmpty();
  }

  [Fact]
  public void OfferTheCardForANoteWhoseFlagIsOn()
  {
    Seen($"{Swap} {Brass}");
    HardBot(true);

    var cut = LandingWithTheCard();

    TextOf(cut.Find("[data-testid=whats-new-headline]")).Should().Be("Hard bots");
  }

  [Fact]
  public void OfferTheCardOnceTheFlagIsSwitchedOnWhileTheLandingPageIsOpen()
  {
    Seen($"{Swap} {Brass}");
    var cut = Render<Home>();
    cut.WaitForAssertion(() => JSInterop.Invocations["localStorage.getItem"].Should().Contain(i => (string?)i.Arguments[0] == WhatsNewMemory.StorageKey));

    HardBot(true);

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=whats-new-headline]")).Should().Be("Hard bots"));
  }

  [Fact]
  public void TakeTheCardAwayOnceTheFlagOfItsOnlyNoteIsSwitchedOff()
  {
    Seen($"{Swap} {Brass}");
    HardBot(true);
    var cut = LandingWithTheCard();

    HardBot(false);

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=whats-new-card]").Should().BeEmpty());
    cut.FindAll(".fan").Should().ContainSingle();
  }

  [Fact]
  public void KeepADismissedCardAwayWhenAFlagBringsAnotherNote()
  {
    var cut = LandingWithTheCard();
    cut.Find("[data-testid=whats-new-dismiss]").Click();

    HardBot(true);

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=play-bots]")).Should().Contain(Words.English.Landing.BotsLineWithHard));   // the page has seen the flag
    cut.FindAll("[data-testid=whats-new-card]").Should().BeEmpty();
  }

  [Fact]
  public void LeaveAHiddenNoteOutOfWhatADismissedCardRemembers()
  {
    var cut = LandingWithTheCard();

    cut.Find("[data-testid=whats-new-dismiss]").Click();

    cut.WaitForAssertion(() => Remembered().Should().Equal($"{Swap} {Brass}"));
  }

  [Fact]
  public void LeaveWhatsNewOutOfTheGameInfoSheetWhenEveryNoteIsBehindAFlagThatIsOff()
  {
    Services.AddSingleton(new ReleaseNotes(
      [new(HardBots, new DateOnly(2026, 12, 15), "Hard bots", "players", ["Hard."], HossFeatures.HardBot)]));

    InfoSheet().FindAll("[data-testid=whats-new-row]").Should().BeEmpty();
  }

  // The game info sheet

  private IRenderedComponent<GameInfoSheet> InfoSheet() => Render<GameInfoSheet>(p => p
    .Add(s => s.Open, true)
    .Add(s => s.View, TableView.For(AnasTurnToFollowSpades(), 1)));

  [Fact]
  public void OfferWhatsNewInTheGameInfoSheetFolded()
  {
    var cut = InfoSheet();

    var row = cut.Find("[data-testid=whats-new-row]");
    TextOf(row).Should().StartWith("What's new");
    row.GetAttribute("aria-expanded").Should().Be("false");
    cut.FindAll("[data-testid=whats-new-list]").Should().BeEmpty();
    Remembered().Should().BeEmpty();
  }

  [Fact]
  public void UnfoldTheNotesInTheGameInfoSheetAndRememberThem()
  {
    var cut = InfoSheet();

    cut.Find("[data-testid=whats-new-row]").Click();

    cut.Find("[data-testid=whats-new-row]").GetAttribute("aria-expanded").Should().Be("true");
    cut.FindAll("[data-testid=whats-new-note]").Select(n => n.GetAttribute("data-id")).Should().Equal(Swap, Brass, Leave);
    cut.WaitForAssertion(() => Remembered().Should().Equal($"{Swap} {Brass}"));
  }

  [Fact]
  public void LeaveWhatsNewOutOfTheGameInfoSheetWithoutNotes()
  {
    Services.AddSingleton(new ReleaseNotes([]));

    InfoSheet().FindAll("[data-testid=whats-new-row]").Should().BeEmpty();
  }
}
