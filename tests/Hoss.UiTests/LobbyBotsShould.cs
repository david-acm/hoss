using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>Filling empty lobby seats with bots: the ADD BOT choice, how a bot seat looks, and the rejections.</summary>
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

  [Fact]
  public void OfferAnEasyAndAMediumBotOnEachTeamsFirstEmptySeat()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));

    var cut = Open();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=seat-1] [data-testid^=add-bot-]").Should().HaveCount(2));
    cut.Find("[data-testid=seat-1] [data-testid=add-bot-EastWest-Easy]").TextContent.Should().Contain("Easy");
    cut.Find("[data-testid=seat-1] [data-testid=add-bot-EastWest-Medium]").TextContent.Should().Contain("Medium");
    cut.FindAll("[data-testid=seat-3] [data-testid^=add-bot-]").Should().BeEmpty("one offer per team: the bot takes its first free seat");
    cut.FindAll("[data-testid=seat-2] [data-testid^=add-bot-NorthSouth-]").Should().HaveCount(2);
    cut.Find("[data-testid=seat-1]").TextContent.Should().Contain("ADD BOT");
  }

  [Fact]
  public void NotOfferABotOnAFullTeam()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Carol", 2));

    var cut = Open();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid^=add-bot-EastWest-]").Should().HaveCount(2));
    cut.FindAll("[data-testid^=add-bot-NorthSouth-]").Should().BeEmpty();
  }

  [Fact]
  public void PostTheTeamAndLevelAndShowTheBotThatSat()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/bots",
      new { gameId = Code, playerId = 2, team = "EastWest", seat = 1, name = "Bix", level = "Medium" });
    var cut = Open();
    cut.WaitForAssertion(() => cut.Find("[data-testid=add-bot-EastWest-Medium]"));

    Api.Game = Game(Code, Player(1, "Alice", 0), Bot(2, "Bix", 1, BotLevel.Medium));
    cut.Find("[data-testid=add-bot-EastWest-Medium]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=seat-1]").TextContent.Should().Contain("Bix"));
    var body = Api.Requests.Last(r => r.Method == HttpMethod.Post && r.PathAndQuery == $"/api/games/{Code}/bots").Body!;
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
    Api.Reject(HttpMethod.Post, $"/api/games/{Code}/bots", title);
    var cut = Open();
    cut.WaitForAssertion(() => cut.Find("[data-testid=add-bot-EastWest-Easy]"));

    cut.Find("[data-testid=add-bot-EastWest-Easy]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Contain(message));
  }
}
