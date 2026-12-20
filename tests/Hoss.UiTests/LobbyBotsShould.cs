using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>Filling empty lobby seats with bots: + ADD BOT (seated players only) and its level sheet, how a bot seat looks, and the rejections.</summary>
public sealed class LobbyBotsShould : UiTest
{
  private const int Code = 4242;

  private IRenderedComponent<Lobby> Open(int? playerId = 1)
  {
    Navigation.NavigateTo(playerId is { } id ? $"/games/{Code}?playerId={id}" : $"/games/{Code}");
    return Render<Lobby>(p => p.Add(l => l.GameId, Code));
  }

  private static PlayerView Bot(int id, string name, int seat, BotLevel level) =>
    Player(id, name, seat, ready: true) with { Bot = level };

  /// <summary>Taps + ADD BOT on <paramref name="team"/>'s seat, then <paramref name="level"/> in the level sheet.</summary>
  private static void AddBot(IRenderedComponent<Lobby> cut, string team, string level)
  {
    cut.Find($"[data-testid=add-bot-{team}]").Click();
    cut.Find($"[data-testid=bot-level-{level}]").Click();
  }

  [Fact]
  public void OfferOneAddBotOnEachTeamsFirstEmptySeatToASeatedPlayer()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));

    var cut = Open();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid^=add-bot-]").Should().HaveCount(2));
    TextOf(cut.Find("[data-testid=seat-1] [data-testid=add-bot-EastWest]")).Should().Be("ADD BOT");
    cut.Find("[data-testid=seat-1] [data-testid=add-bot-EastWest]").GetAttribute("aria-label").Should().Be("Add a bot to the other team");
    cut.Find("[data-testid=seat-2] [data-testid=add-bot-NorthSouth]").GetAttribute("aria-label").Should().Be("Add a bot to your team");
    cut.FindAll("[data-testid=seat-3] [data-testid^=add-bot-]").Should().BeEmpty("one offer per team: the bot takes its first free seat");
  }

  [Fact]
  public void NotOfferABotToSomeoneWhoHasNotSatDown()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));

    var cut = Open(playerId: null);

    cut.WaitForAssertion(() => cut.Find("[data-testid=join-NorthSouth]"));
    cut.FindAll("[data-testid^=add-bot-]").Should().BeEmpty();
  }

  [Fact]
  public void NotOfferABotOnAFullTeam()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Carol", 2));

    var cut = Open();

    cut.WaitForAssertion(() => cut.Find("[data-testid=add-bot-EastWest]"));
    cut.FindAll("[data-testid=add-bot-NorthSouth]").Should().BeEmpty();
  }

  [Fact]
  public void AskTheLevelInTheSameSheetNamingTheTeam()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    var cut = Open();
    cut.WaitForAssertion(() => cut.Find("[data-testid=add-bot-EastWest]"));

    cut.Find("[data-testid=add-bot-EastWest]").Click();

    var sheet = cut.Find("[data-testid=bot-level-sheet]");
    TextOf(sheet.QuerySelector("h2")!).Should().Be("ADD A BOT");
    TextOf(sheet).Should().Contain("Sits with THEM · ready at once.");
    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
  }

  [Fact]
  public void HighlightTheLevelPickedLastTimeHereToo()
  {
    JSInterop.Setup<string?>("localStorage.getItem", Hoss.Ui.BotLevelMemory.StorageKey).SetResult("Easy");
    Api.Game = Game(Code, Player(1, "Alice", 0));
    var cut = Open();
    cut.WaitForAssertion(() => cut.Find("[data-testid=add-bot-NorthSouth]"));

    cut.Find("[data-testid=add-bot-NorthSouth]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=bot-level-Easy] [data-testid=last-time]"));
    TextOf(cut.Find("[data-testid=bot-level-sheet]")).Should().Contain("Sits with US · ready at once.");
  }

  [Fact]
  public void AddNoBotWhenTheSheetIsClosed()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    var cut = Open();
    cut.WaitForAssertion(() => cut.Find("[data-testid=add-bot-EastWest]"));
    cut.Find("[data-testid=add-bot-EastWest]").Click();

    cut.Find("[data-testid=bot-level-close]").Click();

    cut.FindAll("[data-testid=bot-level-sheet]").Should().BeEmpty();
    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
  }

  [Fact]
  public void PostTheTeamAndLevelAndShowTheBotThatSat()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players/1/bots",
      new { gameId = Code, playerId = 2, team = "EastWest", seat = 1, name = "Bix", level = "Medium" });
    var cut = Open();
    cut.WaitForAssertion(() => cut.Find("[data-testid=add-bot-EastWest]"));

    Api.Game = Game(Code, Player(1, "Alice", 0), Bot(2, "Bix", 1, BotLevel.Medium));
    AddBot(cut, "EastWest", "Medium");

    cut.WaitForAssertion(() => cut.Find("[data-testid=seat-1]").TextContent.Should().Contain("Bix"));
    cut.FindAll("[data-testid=bot-level-sheet]").Should().BeEmpty();
    var body = Api.Requests.Last(r => r.Method == HttpMethod.Post && r.PathAndQuery == $"/api/games/{Code}/players/1/bots").Body!;
    using var json = JsonDocument.Parse(body);
    json.RootElement.GetProperty("team").GetString().Should().Be("EastWest");
    json.RootElement.GetProperty("level").GetString().Should().Be("Medium");
    Navigation.Uri.Should().EndWith($"/games/{Code}?playerId=1", "adding a bot doesn't change who this browser is");
  }

  [Fact]
  public void MarkABotSeatWithTheBotIconAndItsLevelAndCountItReady()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0), Bot(2, "Ada", 1, BotLevel.Easy));

    var cut = Open();

    cut.WaitForAssertion(() => cut.Find("[data-testid=seat-1] [data-testid=bot-marker]"));
    var marker = cut.Find("[data-testid=seat-1] [data-testid=bot-marker]");
    marker.GetAttribute("aria-label").Should().Be("Easy bot");
    marker.QuerySelector("svg").Should().NotBeNull("the marker is an icon, not colour alone");
    TextOf(marker).Should().Be("EASY");
    cut.Find("[data-testid=seat-1] [data-testid=ready-chip]").TextContent.Should().Be("Ready");
    cut.FindAll("[data-testid=seat-0] [data-testid=bot-marker]").Should().BeEmpty("people get no marker");
    cut.Find("[data-testid=status]").TextContent.Should().Contain("Waiting for players · 2/4");
  }

  [Theory]
  [InlineData("BotsNeedAHuman", "last seat")]
  [InlineData("TeamFull", "That team is full.")]
  public void ShowWhyTheBotCouldNotSit(string title, string message)
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Api.Reject(HttpMethod.Post, $"/api/games/{Code}/players/1/bots", title);
    var cut = Open();
    cut.WaitForAssertion(() => cut.Find("[data-testid=add-bot-EastWest]"));

    AddBot(cut, "EastWest", "Easy");

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Contain(message));
  }
}
