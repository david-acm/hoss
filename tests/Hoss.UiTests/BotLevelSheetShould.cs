using Hoss.Domain;
using Hoss.Features.CreateGame;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// PLAY WITH BOTS asks for the level after the tap: a sheet (a centred dialog on a desktop) with EASY and MEDIUM, one
/// tap deals. The level picked last is highlighted and tagged LAST TIME, but still asked; the first time MEDIUM is.
/// </summary>
public sealed class BotLevelSheetShould : UiTest
{
  private const int Code = 777001;

  private void RememberedLevel(string stored) =>
    JSInterop.Setup<string?>("localStorage.getItem", BotLevelMemory.StorageKey).SetResult(stored);

  private IRenderedComponent<Home> OpenSheet()
  {
    var cut = Render<Home>();
    cut.Find("input[placeholder='Your name']").Input("Alice");
    cut.Find("[data-testid=play-bots]").Click();
    cut.WaitForAssertion(() => cut.Find("[data-testid=bot-level-sheet]"));
    return cut;
  }

  private void ScriptATableOfBots()
  {
    Api.Reply(HttpMethod.Post, "/api/games", new CreateGameResponse(Code));
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players",
      new { gameId = Code, playerId = 1, name = "Alice", team = "NorthSouth", seat = 0 });
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players/1/bots",
      new { gameId = Code, playerId = 2, team = "NorthSouth", seat = 2, name = "Ada", level = "Easy" });
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players/1/ready", new { gameId = Code, playerId = 1 });
    Api.Game = Game(Code, Player(1, "Alice", 0));
  }

  private static bool Highlighted(IRenderedComponent<Home> cut, string level) =>
    cut.Find($"[data-testid=bot-level-{level}]").GetAttribute("data-highlighted") == "true";

  [Fact]
  public void OpenOnPlayWithBotsAndDealNothingYet()
  {
    var cut = OpenSheet();

    var sheet = cut.Find("[data-testid=bot-level-sheet]");
    sheet.GetAttribute("role").Should().Be("dialog");
    sheet.GetAttribute("aria-modal").Should().Be("true");
    TextOf(sheet.QuerySelector("h2")!).Should().Be("PLAY WITH BOTS");
    TextOf(sheet).Should().Contain("You and a bot partner against two bots.");
    TextOf(cut.Find("[data-testid=bot-level-Easy]")).Should().Contain("EASY").And.Contain("Relaxed bots · good for learning");
    TextOf(cut.Find("[data-testid=bot-level-Medium]")).Should().Contain("MEDIUM").And.Contain("Bid and play like a steady player");
    Api.Requests.Should().BeEmpty();
  }

  [Fact]
  public void HighlightMediumTheFirstTimeWithNoLastTimeTag()
  {
    var cut = OpenSheet();

    Highlighted(cut, "Medium").Should().BeTrue();
    Highlighted(cut, "Easy").Should().BeFalse();
    cut.FindAll("[data-testid=last-time]").Should().BeEmpty();
  }

  [Fact]
  public void HighlightTheLevelPickedLastTimeAndTagIt()
  {
    RememberedLevel("Easy");

    var cut = OpenSheet();

    cut.WaitForAssertion(() => Highlighted(cut, "Easy").Should().BeTrue());
    Highlighted(cut, "Medium").Should().BeFalse();
    TextOf(cut.Find("[data-testid=bot-level-Easy] [data-testid=last-time]")).Should().Be("LAST TIME");
    cut.FindAll("[data-testid=last-time]").Should().ContainSingle();
  }

  [Fact]
  public void IgnoreAStoredLevelItDoesNotKnow()
  {
    RememberedLevel("Impossible");

    var cut = OpenSheet();

    Highlighted(cut, "Medium").Should().BeTrue();
    cut.FindAll("[data-testid=last-time]").Should().BeEmpty();
  }

  [Fact]
  public void CloseWithTheCloseButton()
  {
    var cut = OpenSheet();

    cut.Find("[data-testid=bot-level-close]").Click();

    cut.FindAll("[data-testid=bot-level-sheet]").Should().BeEmpty();
    Api.Requests.Should().BeEmpty();
  }

  [Fact]
  public void CloseOnATapOutside()
  {
    var cut = OpenSheet();

    cut.Find("[data-testid=bot-level-scrim]").Click();

    cut.FindAll("[data-testid=bot-level-sheet]").Should().BeEmpty();
    Api.Requests.Should().BeEmpty();
  }

  [Fact]
  public void CloseOnEscape()
  {
    var cut = OpenSheet();

    cut.Find("[data-testid=bot-level-sheet]").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });

    cut.FindAll("[data-testid=bot-level-sheet]").Should().BeEmpty();
  }

  [Fact]
  public void CloseOnBackAndStayOnThePage()
  {
    var cut = OpenSheet();

    cut.InvokeAsync(() => Navigation.NavigateTo("/privacy"));

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=bot-level-sheet]").Should().BeEmpty());
    Navigation.Uri.Should().Be("http://localhost/");
  }

  [Fact]
  public void DealOnOneTapOfALevel()
  {
    ScriptATableOfBots();
    var cut = OpenSheet();

    cut.Find("[data-testid=bot-level-Medium]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be($"http://localhost/games/{Code}/play?playerId=1"));
    Api.BodyOf<System.Text.Json.JsonElement>(HttpMethod.Post, $"/api/games/{Code}/players/1/bots").GetProperty("level").GetString().Should().Be("Medium");
  }

  [Fact]
  public void RememberTheLevelPicked()
  {
    ScriptATableOfBots();
    var cut = OpenSheet();

    cut.Find("[data-testid=bot-level-Easy]").Click();

    cut.WaitForAssertion(() => JSInterop.Invocations["localStorage.setItem"]
      .Should().Contain(i => (string?)i.Arguments[0] == BotLevelMemory.StorageKey && (string?)i.Arguments[1] == nameof(BotLevel.Easy)));
  }
}
