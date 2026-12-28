using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.Ui.Records;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Records;

/// <summary>
/// Records (flag <c>Records</c>, owner decision 6): a record card kept on this device (localStorage
/// <see cref="RecordMemory.StorageKey"/>), opened from the landing page's foot; each finished game counted once on the
/// game-won screen, which says NEW BEST when one is set and shows a small toast for a feat earned. Off: nothing is
/// recorded or shown.
/// </summary>
public sealed class RecordsShould : UiTest
{
  private const int Ana = 1;

  private void RecordsOn() => Flags.Set(new Dictionary<string, bool> { [HossFeatures.Records] = true });

  private void Stored(RecordBook book) =>
    JSInterop.Setup<string?>("localStorage.getItem", RecordMemory.StorageKey).SetResult(JsonSerializer.Serialize(book, JsonSerializerOptions.Web));

  private IReadOnlyList<RecordBook> Written() =>
    [.. JSInterop.Invocations["localStorage.setItem"]
      .Where(i => (string?)i.Arguments[0] == RecordMemory.StorageKey)
      .Select(i => JsonSerializer.Deserialize<RecordBook>((string)i.Arguments[1]!, JsonSerializerOptions.Web)!)];

  private IRenderedComponent<Game> GameWon(GameResponse game, int playerId = Ana)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game-won]").Should().NotBeNull());
    return cut;
  }

  // Flag off: exactly as before

  [Fact]
  public void OfferNoRecordsOnTheLandingPageWhileTheFlagIsOff()
  {
    var cut = Render<Home>();

    cut.FindAll("[data-testid=records-link]").Should().BeEmpty();
  }

  [Fact]
  public void RecordNothingAndShowNothingOnTheGameWonScreenWhileTheFlagIsOff()
  {
    var cut = GameWon(Won());

    cut.WaitForAssertion(() => cut.Find("[data-testid=won-headline]"));
    Written().Should().BeEmpty();
    JSInterop.Invocations["localStorage.getItem"].Should().NotContain(i => (string?)i.Arguments[0] == RecordMemory.StorageKey);
    cut.FindAll("[data-testid=won-new-best]").Should().BeEmpty();
    cut.FindAll("[data-testid=feat-toast]").Should().BeEmpty();
  }

  // The game-won screen

  [Fact]
  public void CountTheFinishedGameOnceOnThisDevice()
  {
    RecordsOn();

    var cut = GameWon(Won());

    cut.WaitForAssertion(() => Written().Should().ContainSingle());
    var book = Written()[0];
    book.Counted.Should().Equal(Code);
    (book.Played, book.Won, book.HossesMade).Should().Be((1, 1, 2));
  }

  [Fact]
  public void ShowAToastForAFeatEarned()
  {
    RecordsOn();

    var cut = GameWon(Won());

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=feat-toast]")).Should().Contain("First Hoss"));
  }

  [Fact]
  public void CloseTheToastWhenTapped()
  {
    RecordsOn();
    var cut = GameWon(Won());
    cut.WaitForAssertion(() => cut.Find("[data-testid=feat-toast]"));

    cut.Find("[data-testid=feat-toast]").Click();

    cut.FindAll("[data-testid=feat-toast]").Should().BeEmpty();
  }

  [Fact]
  public void SayNewBestWhenTheGameSetOne()
  {
    RecordsOn();

    var cut = GameWon(Won());

    // Them led 8 to 1 after hand 4 (Tables.NorthSouthWinHistory): a comeback from 7 down.
    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=won-new-best]")).Should().Be("NEW BEST · Comeback from 7 down"));
  }

  [Fact]
  public void HideTheNewBestAndTheToastWhenTheFlagIsSwitchedOff()
  {
    RecordsOn();
    var cut = GameWon(Won());
    cut.WaitForAssertion(() => cut.Find("[data-testid=won-new-best]"));

    Flags.Set(new Dictionary<string, bool> { [HossFeatures.Records] = false });

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=won-new-best]").Should().BeEmpty());
    cut.FindAll("[data-testid=feat-toast]").Should().BeEmpty();
  }

  [Fact]
  public void CountTheGameOnceTheFlagIsSwitchedOnOverTheScreen()
  {
    var cut = GameWon(Won());

    RecordsOn();

    cut.WaitForAssertion(() => cut.Find("[data-testid=won-new-best]"));
    Written().Should().ContainSingle();
  }

  [Fact]
  public void CountTheGameOnceHoweverOftenTheScreenIsDrawnWhileTheDeviceAnswers()
  {
    RecordsOn();
    var stored = JSInterop.Setup<string?>("localStorage.getItem", RecordMemory.StorageKey);   // the device takes its time
    var cut = GameWon(Won());

    cut.Render();
    cut.Render();
    stored.SetResult(null);

    cut.WaitForAssertion(() => cut.Find("[data-testid=won-new-best]"));
    JSInterop.Invocations.Where(i => Equals(i.Arguments.FirstOrDefault(), RecordMemory.StorageKey)).Select(i => i.Identifier)
      .Should().Equal("localStorage.getItem", "localStorage.setItem");
  }

  [Fact]
  public void KeepAClosedToastClosedWhenTheScreenIsDrawnAgain()
  {
    RecordsOn();
    var cut = GameWon(Won());
    cut.WaitForAssertion(() => cut.Find("[data-testid=feat-toast]"));
    cut.Find("[data-testid=feat-toast]").Click();

    cut.Render();

    cut.FindAll("[data-testid=feat-toast]").Should().BeEmpty();
    cut.FindAll("[data-testid=won-new-best]").Should().ContainSingle("the new best stays");
  }

  [Fact]
  public void NotCountAGameAlreadyCountedNorCelebrateItAgain()
  {
    RecordsOn();
    var counted = RecordBook.Empty.After(Won(), Ana).Book;
    Stored(counted);

    var cut = GameWon(Won());

    cut.WaitForAssertion(() => JSInterop.Invocations["localStorage.getItem"].Should().Contain(i => (string?)i.Arguments[0] == RecordMemory.StorageKey));
    Written().Should().BeEmpty();
    cut.FindAll("[data-testid=won-new-best]").Should().BeEmpty();
    cut.FindAll("[data-testid=feat-toast]").Should().BeEmpty();
  }

  [Fact]
  public void CountNothingForAViewerWithoutASeat()
  {
    RecordsOn();
    Api.Game = Won();
    Navigation.NavigateTo($"/games/{Code}/play");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game-won]"));

    Written().Should().BeEmpty();
  }

  // The landing page

  [Fact]
  public void OfferAQuietRecordsLinkAtTheFootWhenTheFlagIsOn()
  {
    RecordsOn();

    var cut = Render<Home>();

    TextOf(cut.Find(".foot [data-testid=records-link]")).Should().Be("Records");
  }

  [Fact]
  public void ShowTheRecordKeptOnThisDevice()
  {
    RecordsOn();
    Stored(RecordBook.Empty with
    {
      Played = 14, Won = 9, HossesCalled = 4, HossesMade = 3, DoubleHossesCalled = 1, DoubleHossesMade = 1, SetsOnThem = 5,
      BestComeback = 18, Streak = 2, LongestStreak = 4, Feats = [Feat.FirstHoss], Counted = [1, 2],
    });
    var cut = Render<Home>();

    cut.Find("[data-testid=records-link]").Click();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=records-played]")).Should().Contain("14"));
    var sheet = cut.Find("[data-testid=records-sheet]");
    TextOf(sheet).Should().Contain("YOUR RECORD").And.Contain("Kept on this device");
    TextOf(cut.Find("[data-testid=records-won]")).Should().Contain("9");
    TextOf(cut.Find("[data-testid=records-hosses]")).Should().Contain("3 of 4");
    TextOf(cut.Find("[data-testid=records-double-hosses]")).Should().Contain("1 of 1");
    TextOf(cut.Find("[data-testid=records-sets]")).Should().Contain("SETS ON THEM").And.Contain("5");
    TextOf(cut.Find("[data-testid=records-comeback]")).Should().Contain("18 down");
    TextOf(cut.Find("[data-testid=records-streak]")).Should().Contain("4");
    cut.FindAll("[data-testid=records-feat][data-earned=true]").Select(e => e.GetAttribute("data-feat")).Should().Equal(nameof(Feat.FirstHoss));
    cut.FindAll("[data-testid=records-feat]").Should().HaveCount(Enum.GetValues<Feat>().Length);
  }

  [Fact]
  public void SayHowARecordStartsWhenThereIsNoneYet()
  {
    RecordsOn();
    var cut = Render<Home>();

    cut.Find("[data-testid=records-link]").Click();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=records-empty]")).Should().Be("Finish a game to start your record."));
  }

  [Fact]
  public void CloseTheRecordCard()
  {
    RecordsOn();
    var cut = Render<Home>();
    cut.Find("[data-testid=records-link]").Click();

    cut.Find("[data-testid=records-close]").Click();

    cut.FindAll("[data-testid=records-sheet]").Should().BeEmpty();
  }

  [Theory]
  [InlineData("scrim")]
  [InlineData("escape")]
  [InlineData("back")]
  public void CloseTheRecordCardFromOutsideItToo(string how)
  {
    RecordsOn();
    var cut = Render<Home>();
    cut.Find("[data-testid=records-link]").Click();
    cut.WaitForAssertion(() => cut.Find("[data-testid=records-empty]"));

    switch (how)
    {
      case "scrim":
        cut.Find("[data-testid=records-scrim]").Click();
        break;
      case "escape":
        cut.Find("[data-testid=records-sheet]").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });
        break;
      default:
        Navigation.NavigateTo("/privacy");
        break;
    }

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=records-sheet]").Should().BeEmpty());
    if (how == "back")
      Navigation.Uri.Should().Be("http://localhost/");
  }

  [Fact]
  public void CountTheRememberedGameTheLandingPageFindsFinished()
  {
    RecordsOn();
    JSInterop.Setup<string?>("localStorage.getItem", SeatMemory.StorageKey)
      .SetResult(JsonSerializer.Serialize(new RememberedSeat(Code, Ana, "Ana"), JsonSerializerOptions.Web));
    Api.Game = Won();

    var cut = Render<Home>();

    cut.WaitForAssertion(() => Written().Should().ContainSingle().Which.Counted.Should().Equal(Code));
  }

  [Fact]
  public void LeaveTheRememberedFinishedGameUncountedWhileTheFlagIsOff()
  {
    JSInterop.Setup<string?>("localStorage.getItem", SeatMemory.StorageKey)
      .SetResult(JsonSerializer.Serialize(new RememberedSeat(Code, Ana, "Ana"), JsonSerializerOptions.Web));
    Api.Game = Won();

    var cut = Render<Home>();

    cut.WaitForAssertion(() => JSInterop.Invocations["localStorage.removeItem"].Should().NotBeEmpty());
    Written().Should().BeEmpty();
  }
}
