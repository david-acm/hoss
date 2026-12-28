using System.Net;
using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Features.Rematch;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>The game-won screen: the hand-by-hand history and the one-tap rematch.</summary>
public sealed class GameWonShould : UiTest
{
  private const int Ana = 1, Ben = 2, Rematch = 5150;

  private IRenderedComponent<Game> Open(GameResponse game, int? playerId = Ana)
  {
    Api.Game = game;
    Navigation.NavigateTo(playerId is { } id ? $"/games/{Code}/play?playerId={id}" : $"/games/{Code}/play");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game-won]").Should().NotBeNull());
    return cut;
  }

  private static IReadOnlyList<string> Rows(IRenderedComponent<Game> cut) =>
    [.. cut.FindAll("[data-testid=hand-history] tbody tr").Select(TextOf)];

  [Fact]
  public void ListTheMostRecentHandsFromOurSideAfterOneRowForTheEarlierOnes()
  {
    var cut = Open(Won());

    var table = cut.Find("[data-testid=hand-history]");
    TextOf(table.QuerySelector("thead")!).Should().Be("HAND CONTRACT +/− US THEM");
    Rows(cut).Should().Equal(
      "1–4 4 earlier hands",
      "5 Our Hoss, 6 of 6 Ana +12 13 8",
      "6 Their Hoss, 6 of 6 Ben +12 13 20",
      "7 We bid 5, took 5 Cy +5 18 20",
      "8 They bid 4, took 4 Dee +4 18 24",
      "9 We bid 4, took 5 Ana +5 23 24",
      "10 Our Hoss, 6 of 6 Ana +12 35 24");
  }

  [Fact]
  public void ShowTheSameHandsAsTheirsToTheOtherTeam()
  {
    var cut = Open(Won(), Ben);

    Rows(cut).Last().Should().Be("10 Their Hoss, 6 of 6 Ana +12 24 35");
    cut.FindAll("[data-testid=history-row]").Last().ClassList.Should().Contain("them");
  }

  // Owner decision 12: a set Hoss stops at the first lost trick, so its row says what the lone player took, not "of 6".
  [Fact]
  public void SayHowManyTricksASetHossTook()
  {
    var cut = Open(Won() with { History = [Hand(1, bidder: 0, Bid.Hoss, tricks: 1, points: -12, -12, 0), Hand(2, bidder: 1, Bid.DoubleHoss, tricks: 0, points: -24, -12, -24)] });

    Rows(cut).Should().Equal(
      "1 Our Hoss, took 1 Ana −12 -12 0",
      "2 Their Double Hoss, took 0 Ben −24 -12 -24");
  }

  [Fact]
  public void MarkASetHandAsALoss()
  {
    var cut = Open(Won() with { History = [.. NorthSouthWinHistory.Take(3)] });

    Rows(cut).Should().Equal(
      "1 We bid 2, took 4 Cy +4 4 0",
      "2 They bid 3, took 4 Ben +4 4 4",
      "3 We bid 3, took 2 Ana −3 1 4");
    cut.FindAll("[data-testid=history-points]")[2].ClassList.Should().Contain("set");
    cut.FindAll("[data-testid=history-earlier]").Should().BeEmpty();
  }

  [Fact]
  public void StartTheRematchAndGoToItsLobby()
  {
    var cut = Open(Won());
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players/{Ana}/rematch", new RematchResponse(Code, Rematch));

    var button = cut.Find("[data-testid=play-again]");
    button.TextContent.Trim().Should().Be("PLAY AGAIN");
    button.Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().EndWith($"/games/{Rematch}?playerId={Ana}"));
    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post && r.PathAndQuery == "/api/games", "the old new-lobby behaviour is gone");
  }

  [Fact]
  public void OfferToJoinTheRematchSomeoneElseStartedLive()
  {
    var cut = Open(Won());
    Api.Game = Won() with { RematchGameId = Rematch };

    cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => cut.Find("[data-testid=play-again]").TextContent.Trim().Should().Be("JOIN REMATCH"));
    cut.Find("[data-testid=play-again]").Click();
    Navigation.Uri.Should().EndWith($"/games/{Rematch}?playerId={Ana}");
    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
  }

  [Fact]
  public void FollowTheRematchWhenAnotherPressWonTheRace()
  {
    var cut = Open(Won());
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players/{Ana}/rematch", HttpStatusCode.Conflict);
    Api.Game = Won() with { RematchGameId = Rematch };

    cut.Find("[data-testid=play-again]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().EndWith($"/games/{Rematch}?playerId={Ana}"));
    Session.Error.Should().BeNull();
  }

  [Fact]
  public void NotLetASpectatorStartARematch()
  {
    var cut = Open(Won(), playerId: null);

    cut.Find("[data-testid=play-again]").HasAttribute("disabled").Should().BeTrue();
  }

  private const string TipPromptKey = "hoss-tip-prompt";

  private void SeedTipPrompt(int winsSinceShown, int shownCount, string? lastShownAt = null, int? lastCountedGame = null)
  {
    var json = JsonSerializer.Serialize(new
    {
      v = 1,
      winsSinceShown,
      shownCount,
      lastShownAt,
      lastCountedGame,
    });
    JSInterop.Setup<string?>("localStorage.getItem", TipPromptKey).SetResult(json);
  }

  private JsonElement? LastTipPromptWrite()
  {
    var calls = JSInterop.Invocations.Where(i =>
      i.Identifier == "localStorage.setItem" && Equals(i.Arguments[0], TipPromptKey)).ToList();
    if (calls.Count == 0)
      return null;
    return JsonDocument.Parse((string)calls[^1].Arguments[1]!).RootElement.Clone();
  }

  [Fact]
  public void HideSupportAfterTheGameWhenTipJarIsOffAndNeverTouchStorage()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = false });

    var cut = Open(Won());

    cut.FindAll("[data-testid=support-hoss]").Should().BeEmpty();
    JSInterop.Invocations.Should().NotContain(i =>
      (i.Identifier == "localStorage.getItem" || i.Identifier == "localStorage.setItem")
      && (Equals(i.Arguments[0], TipPromptKey) || Equals(i.Arguments[0], SupporterMemory.StorageKey)));
  }

  [Fact]
  public void WaitUntilTheThirdWinBeforeShowingTheFirstSupportPrompt()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });

    // Win #1 on a fresh device: hidden, records winsSinceShown = 1.
    var cut1 = Open(Won());
    cut1.FindAll("[data-testid=support-hoss]").Should().BeEmpty();
    var after1 = LastTipPromptWrite();
    after1.Should().NotBeNull("win #1 must be recorded in hoss-tip-prompt");
    after1!.Value.GetProperty("v").GetInt32().Should().Be(1);
    after1.Value.GetProperty("winsSinceShown").GetInt32().Should().Be(1);
    after1.Value.GetProperty("shownCount").GetInt32().Should().Be(0);
    after1.Value.GetProperty("lastCountedGame").GetInt32().Should().Be(Code);

    // Win #2: still hidden.
    SeedTipPrompt(winsSinceShown: 1, shownCount: 0, lastCountedGame: Code);
    var game2 = Code + 1;
    Api.Game = Won() with { GameId = game2 };
    Navigation.NavigateTo($"/games/{game2}/play?playerId={Ana}");
    var cut2 = Render<Game>(p => p.Add(g => g.GameId, game2));
    cut2.WaitForAssertion(() => cut2.Find("[data-testid=game-won]").Should().NotBeNull());
    cut2.FindAll("[data-testid=support-hoss]").Should().BeEmpty();
    LastTipPromptWrite()!.Value.GetProperty("winsSinceShown").GetInt32().Should().Be(2);
  }

  [Fact]
  public void OfferSupportOnTheThirdWinWithTheFirstLineAndRecordTheShowing()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    SeedTipPrompt(winsSinceShown: 2, shownCount: 0, lastCountedGame: Code - 1);

    var cut = Open(Won());

    cut.WaitForAssertion(() =>
      TextOf(cut.Find("[data-testid=support-hoss]")).Should().Be("SUPPORT"));
    var saved = LastTipPromptWrite();
    saved.Should().NotBeNull();
    saved!.Value.GetProperty("winsSinceShown").GetInt32().Should().Be(0);
    saved.Value.GetProperty("shownCount").GetInt32().Should().Be(1);
    saved.Value.GetProperty("lastShownAt").GetString().Should().Be(DateOnly.FromDateTime(Clock.GetLocalNow().DateTime).ToString("yyyy-MM-dd"));
    saved.Value.GetProperty("lastCountedGame").GetInt32().Should().Be(Code);
  }

  [Theory]
  [InlineData(4, 13, false)]   // 5th win, but only 13 days elapsed (< 14)
  [InlineData(3, 20, false)]   // 20 days elapsed, but only 4th win (< 5)
  [InlineData(4, 14, true)]    // 5th win AND 14 days elapsed -> show
  public void RequireFiveWinsAndFourteenDaysBeforeShowingAgain(int priorWins, int daysElapsed, bool shouldShow)
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    var today = DateOnly.FromDateTime(Clock.GetLocalNow().DateTime);
    var lastShown = today.AddDays(-daysElapsed).ToString("yyyy-MM-dd");
    SeedTipPrompt(winsSinceShown: priorWins, shownCount: 1, lastShownAt: lastShown, lastCountedGame: Code - 1);

    var cut = Open(Won());

    if (shouldShow)
    {
      cut.WaitForAssertion(() =>
        TextOf(cut.Find("[data-testid=support-hoss]")).Should().Be("SUPPORT"));
      var saved = LastTipPromptWrite()!.Value;
      saved.GetProperty("winsSinceShown").GetInt32().Should().Be(0);
      saved.GetProperty("shownCount").GetInt32().Should().Be(2);
    }
    else
    {
      cut.FindAll("[data-testid=support-hoss]").Should().BeEmpty();
      var saved = LastTipPromptWrite()!.Value;
      saved.GetProperty("winsSinceShown").GetInt32().Should().Be(priorWins + 1);
      saved.GetProperty("shownCount").GetInt32().Should().Be(1);
    }
  }

  [Fact]
  public void ShowSupportPromptAtMostOncePerSession()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    SeedTipPrompt(winsSinceShown: 2, shownCount: 0, lastCountedGame: Code - 1);

    var first = Open(Won());
    first.WaitForAssertion(() => first.FindAll("[data-testid=support-hoss]").Should().ContainSingle());

    // Even if storage satisfies repeat thresholds on a later game in the same session, do not prompt twice.
    var oldDate = DateOnly.FromDateTime(Clock.GetLocalNow().DateTime).AddDays(-30).ToString("yyyy-MM-dd");
    SeedTipPrompt(winsSinceShown: 5, shownCount: 1, lastShownAt: oldDate, lastCountedGame: Code);
    var nextGame = Code + 1;
    Api.Game = Won() with { GameId = nextGame };
    Navigation.NavigateTo($"/games/{nextGame}/play?playerId={Ana}");
    var second = Render<Game>(p => p.Add(g => g.GameId, nextGame));
    second.WaitForAssertion(() => second.Find("[data-testid=game-won]").Should().NotBeNull());

    second.FindAll("[data-testid=support-hoss]").Should().BeEmpty();
  }

  [Fact]
  public void CountAWinOnceHoweverOftenTheScreenIsDrawnWhileTheDeviceAnswers()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    var stored = JSInterop.Setup<string?>("localStorage.getItem", TipPromptKey);   // the device takes its time
    var cut = Open(Won());

    cut.Render();
    cut.Render();
    stored.SetResult("""{"v":1,"winsSinceShown":2,"shownCount":0}""");

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=support-hoss]").Should().ContainSingle());
    JSInterop.Invocations.Where(i => Equals(i.Arguments.FirstOrDefault(), TipPromptKey)).Select(i => i.Identifier)
      .Should().Equal("localStorage.getItem", "localStorage.setItem");
  }

  [Fact]
  public void OfferSupportOnceTheTipJarIsSwitchedOnOverTheScreen()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = false });
    SeedTipPrompt(winsSinceShown: 2, shownCount: 0, lastCountedGame: Code - 1);
    var cut = Open(Won());
    cut.FindAll("[data-testid=support-hoss]").Should().BeEmpty();

    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=support-hoss]").Should().ContainSingle());
  }

  // Owner feedback on #373: a short label, so the button keeps its height and padding in both languages.
  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  [InlineData(6)]
  public void LabelTheSupportButtonShortlyInEnglishAndSpanish(int shownCount)
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true, ["Spanish"] = true });
    var oldDate = DateOnly.FromDateTime(Clock.GetLocalNow().DateTime).AddDays(-20).ToString("yyyy-MM-dd");
    SeedTipPrompt(winsSinceShown: 5, shownCount: shownCount, lastShownAt: shownCount == 0 ? null : oldDate, lastCountedGame: Code - 1);

    var cut = Open(Won());
    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=support-hoss]")).Should().Be("SUPPORT"));

    // Redrawing in Spanish keeps the button without counting the game twice.
    var writesBefore = JSInterop.Invocations.Count(i => i.Identifier == "localStorage.setItem" && Equals(i.Arguments[0], TipPromptKey));
    var cutEs = Render<Game>(p => p
      .AddCascadingValue(Words.Spanish)
      .Add(g => g.GameId, Code));
    cutEs.WaitForAssertion(() => TextOf(cutEs.Find("[data-testid=support-hoss]")).Should().Be("APOYAR"));
    var writesAfter = JSInterop.Invocations.Count(i => i.Identifier == "localStorage.setItem" && Equals(i.Arguments[0], TipPromptKey));
    writesAfter.Should().Be(writesBefore, "redrawing the same game must not count it twice");
  }

  private static IReadOnlyList<string?> Actions(IRenderedComponent<Game> cut) =>
    [.. cut.FindAll(".actions button").Select(b => b.GetAttribute("data-testid"))];

  // Owner feedback on #373: two buttons at the foot. Offered support: PLAY AGAIN + SUPPORT HOSS, HOME a corner icon.
  [Fact]
  public void PutSupportBesidePlayAgainAndHomeInTheCornerWhenSupportIsOffered()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    SeedTipPrompt(winsSinceShown: 2, shownCount: 0, lastCountedGame: Code - 1);

    var cut = Open(Won());

    cut.WaitForAssertion(() => Actions(cut).Should().Equal("play-again", "support-hoss"));
    cut.Find("[data-testid=support-hoss] [data-testid=support-heart]").GetAttribute("aria-hidden").Should().Be("true");
    var home = cut.Find("[data-testid=home-corner]");
    home.GetAttribute("aria-label").Should().Be("Home");
    cut.FindAll("[data-testid=home]").Should().BeEmpty();
  }

  [Fact]
  public void GoHomeFromTheCornerWhenSupportIsOffered()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    SeedTipPrompt(winsSinceShown: 2, shownCount: 0, lastCountedGame: Code - 1);
    var cut = Open(Won());
    cut.WaitForAssertion(() => cut.Find("[data-testid=home-corner]").Should().NotBeNull());

    cut.Find("[data-testid=home-corner]").Click();

    Navigation.Uri.Should().Be(Navigation.BaseUri);
  }

  [Fact]
  public void NameTheCornerHomeButtonInSpanish()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true, ["Spanish"] = true });
    SeedTipPrompt(winsSinceShown: 2, shownCount: 0, lastCountedGame: Code - 1);
    Open(Won());

    var es = Render<Game>(p => p.AddCascadingValue(Words.Spanish).Add(g => g.GameId, Code));

    es.WaitForAssertion(() => es.Find("[data-testid=home-corner]").GetAttribute("aria-label").Should().Be("Inicio"));
  }

  // A supporter (or a win with no prompt due) keeps the two buttons it had: PLAY AGAIN + HOME, and no corner icon.
  [Fact]
  public void KeepHomeBesidePlayAgainForSupporters()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    JSInterop.Setup<string?>("localStorage.getItem", SupporterMemory.StorageKey).SetResult("true");
    SeedTipPrompt(winsSinceShown: 5, shownCount: 0, lastCountedGame: Code - 1);

    var cut = Open(Won());

    Actions(cut).Should().Equal("play-again", "home");
    cut.FindAll("[data-testid=home-corner]").Should().BeEmpty();
  }

  [Fact]
  public async Task BringHomeBackBesidePlayAgainOncePlayerBecomesASupporter()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    SeedTipPrompt(winsSinceShown: 2, shownCount: 0, lastCountedGame: Code - 1);
    var cut = Open(Won());
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=home-corner]").Should().ContainSingle());

    await Services.GetRequiredService<SupporterMemory>().ThankAsync();

    cut.WaitForAssertion(() => Actions(cut).Should().Equal("play-again", "home"));
    cut.FindAll("[data-testid=home-corner]").Should().BeEmpty();
  }

  [Fact]
  public async Task HideSupportLinkOncePlayerBecomesASupporter()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    SeedTipPrompt(winsSinceShown: 2, shownCount: 0, lastCountedGame: Code - 1);
    var cut = Open(Won());
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=support-hoss]").Should().ContainSingle());

    await Services.GetRequiredService<SupporterMemory>().ThankAsync();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=support-hoss]").Should().BeEmpty());
  }

  [Fact]
  public void NeverOfferSupportToSupporters()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    JSInterop.Setup<string?>("localStorage.getItem", SupporterMemory.StorageKey).SetResult("true");
    SeedTipPrompt(winsSinceShown: 5, shownCount: 0, lastCountedGame: Code - 1);

    var cut = Open(Won());

    cut.FindAll("[data-testid=support-hoss]").Should().BeEmpty();
  }

  [Fact]
  public void HideSupportWhenStorageCannotBeRead()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    JSInterop.Setup<string?>("localStorage.getItem", TipPromptKey).SetException(new JSException("blocked"));

    var cut = Open(Won());

    cut.FindAll("[data-testid=support-hoss]").Should().BeEmpty();
  }

  [Fact]
  public void NeverOfferSupportAfterALoss()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    SeedTipPrompt(winsSinceShown: 5, shownCount: 0, lastCountedGame: Code - 1);

    var cut = Open(Won(), Ben);

    cut.FindAll("[data-testid=support-hoss]").Should().BeEmpty();
  }

  [Fact]
  public void OpenAndCloseTheSupportSheetFromTheGameWonScreen()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    SeedTipPrompt(winsSinceShown: 2, shownCount: 0, lastCountedGame: Code - 1);
    Api.Reply(HttpMethod.Post, "/api/usage", HttpStatusCode.NoContent);
    var cut = Open(Won());

    cut.WaitForAssertion(() => cut.Find("[data-testid=support-hoss]").Should().NotBeNull());
    cut.Find("[data-testid=support-hoss]").Click();
    cut.Find("[data-testid=support-sheet]").Should().NotBeNull();
    cut.WaitForAssertion(() => Api.Usage.Should().ContainSingle(u => u.Event == "TipSheetOpened"));

    cut.Find("[data-testid=close-support]").Click();
    cut.FindAll("[data-testid=support-sheet]").Should().BeEmpty();
    cut.Find("[data-testid=game-won]").Should().NotBeNull();
  }
}
