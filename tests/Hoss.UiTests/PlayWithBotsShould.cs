using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.CreateGame;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// The landing page's one-tap game against bots: the person, a bot partner and two bot opponents of one level,
/// everyone ready, straight to the table. It only composes existing calls.
/// </summary>
public sealed class PlayWithBotsShould : UiTest
{
  private const int Code = 777001;
  private const int Me = 1;

  private void ScriptATableOfBots()
  {
    Api.Reply(HttpMethod.Post, "/api/games", new CreateGameResponse(Code));
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players",
      new { gameId = Code, playerId = Me, name = "Alice", team = "NorthSouth", seat = 0 });
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/bots",
      new { gameId = Code, playerId = 2, team = "NorthSouth", seat = 2, name = "Ada", level = "Easy" });
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players/{Me}/ready", new { gameId = Code, playerId = Me });
    Api.Game = Game(Code, Player(Me, "Alice", 0));
  }

  private IRenderedComponent<Home> NamedLanding(string name = "Alice")
  {
    var cut = Render<Home>();
    cut.Find("input[placeholder='Your name']").Input(name);
    return cut;
  }

  private List<(string Path, string? Body)> Posts() =>
    Api.Requests.Where(r => r.Method == HttpMethod.Post).Select(r => (r.PathAndQuery, r.Body)).ToList();

  private static (string Team, string Level) BotBody(string? body)
  {
    using var json = JsonDocument.Parse(body!);
    return (json.RootElement.GetProperty("team").GetString()!, json.RootElement.GetProperty("level").GetString()!);
  }

  [Fact]
  public void OfferAnEasyAndAMediumTableOnlyOnceANameIsEntered()
  {
    var cut = Render<Home>();

    cut.Find("[data-testid=play-bots-Easy]").HasAttribute("disabled").Should().BeTrue();
    cut.Find("[data-testid=play-bots-Medium]").HasAttribute("disabled").Should().BeTrue();

    cut.Find("input[placeholder='Your name']").Input("Alice");

    cut.Find("[data-testid=play-bots-Easy]").HasAttribute("disabled").Should().BeFalse();
    cut.Find("[data-testid=play-bots-Medium]").HasAttribute("disabled").Should().BeFalse();
  }

  [Theory]
  [InlineData("Easy")]
  [InlineData("Medium")]
  public void CreateJoinAddAPartnerAndTwoOpponentsOfTheLevelThenReadyUpInThatOrder(string level)
  {
    ScriptATableOfBots();
    var cut = NamedLanding();

    cut.Find($"[data-testid=play-bots-{level}]").Click();

    cut.WaitForAssertion(() => Posts().Should().HaveCount(6));
    var posts = Posts();
    posts.Select(p => p.Path).Should().Equal(
      "/api/games",
      $"/api/games/{Code}/players",
      $"/api/games/{Code}/bots",
      $"/api/games/{Code}/bots",
      $"/api/games/{Code}/bots",
      $"/api/games/{Code}/players/{Me}/ready");

    using (var join = JsonDocument.Parse(posts[1].Body!))
    {
      join.RootElement.GetProperty("name").GetString().Should().Be("Alice");
      join.RootElement.GetProperty("team").GetString().Should().Be("NorthSouth");
    }

    BotBody(posts[2].Body).Should().Be(("NorthSouth", level), "the first bot is the person's partner");
    BotBody(posts[3].Body).Should().Be(("EastWest", level));
    BotBody(posts[4].Body).Should().Be(("EastWest", level));
  }

  [Fact]
  public void OpenTheTableAsThePersonSeated()
  {
    ScriptATableOfBots();
    var cut = NamedLanding();

    cut.Find("[data-testid=play-bots-Easy]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be($"http://localhost/games/{Code}/play?playerId={Me}"));
    Session.PlayerId.Should().Be(Me);
  }

  [Fact]
  public void ShowWhyABotCouldNotSitAndStayOnTheLandingPage()
  {
    ScriptATableOfBots();
    Api.Reject(HttpMethod.Post, $"/api/games/{Code}/bots", "TeamFull");
    var cut = NamedLanding();

    cut.Find("[data-testid=play-bots-Easy]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Contain("That team is full."));
    Navigation.Uri.Should().Be("http://localhost/");
    Posts().Select(p => p.Path).Should().NotContain($"/api/games/{Code}/players/{Me}/ready", "nothing after the failed call");
  }

  [Fact]
  public void SayWhenTheGameCouldNotBeCreated()
  {
    Api.Reply(HttpMethod.Post, "/api/games", System.Net.HttpStatusCode.InternalServerError);
    var cut = NamedLanding();

    cut.Find("[data-testid=play-bots-Medium]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Contain("went wrong"));
    Navigation.Uri.Should().Be("http://localhost/");
    Posts().Should().ContainSingle("nobody is seated in a game that wasn't created");
  }
}
