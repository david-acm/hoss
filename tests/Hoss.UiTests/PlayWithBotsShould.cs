using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.PlayWithBots;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// The landing page's one-tap game against bots: the person, a bot partner and two bot opponents of one level,
/// everyone ready, straight to the table, once a level is picked in the sheet. One call: the server sets the table up
/// (docs/decisions/0010-server-sends-results.md).
/// </summary>
public sealed class PlayWithBotsShould : UiTest
{
  private const int Code = 777001;
  private const int Me = 1;
  private const string Token = "alices-seat-token";

  private void ScriptATableOfBots()
  {
    Api.Reply(HttpMethod.Post, PlayWithBots.Route,
      new { gameId = Code, playerId = Me, team = "NorthSouth", seat = 0, seatToken = Token });
    Api.Game = Game(Code, Player(Me, "Alice", 0));
  }

  private IRenderedComponent<Home> NamedLanding(string name = "Alice")
  {
    var cut = Render<Home>();
    cut.Find("input[placeholder='Your name']").Input(name);
    return cut;
  }

  /// <summary>PLAY WITH BOTS, then the level in the sheet: one tap deals.</summary>
  private static void Deal(IRenderedComponent<Home> cut, string level)
  {
    cut.Find("[data-testid=play-bots]").Click();
    cut.Find($"[data-testid=bot-level-{level}]").Click();
  }

  private List<(string Path, string? Body)> Posts() =>
    Api.Requests.Where(r => r.Method == HttpMethod.Post).Select(r => (r.PathAndQuery, r.Body)).ToList();

  [Theory]
  [InlineData("Easy")]
  [InlineData("Medium")]
  public void AskTheServerForTheWholeTableInOneCall(string level)
  {
    ScriptATableOfBots();
    var cut = NamedLanding();

    Deal(cut, level);

    cut.WaitForAssertion(() => Navigation.Uri.Should().Contain("/play"));
    var post = Posts().Should().ContainSingle().Subject;
    post.Path.Should().Be(PlayWithBots.Route);
    using var body = JsonDocument.Parse(post.Body!);
    body.RootElement.GetProperty("name").GetString().Should().Be("Alice");
    body.RootElement.GetProperty("level").GetString().Should().Be(level);
    body.RootElement.GetProperty("team").GetString().Should().Be("NorthSouth");
    body.RootElement.GetProperty("learn").GetBoolean().Should().BeFalse();
  }

  [Fact]
  public void ReadTheTableWithTheSeatsToken()
  {
    ScriptATableOfBots();
    var cut = NamedLanding();

    Deal(cut, "Easy");

    cut.WaitForAssertion(() => Api.SeatTokens.Should().Contain(r => r.PathAndQuery == $"/api/games/{Code}?playerId={Me}" && r.Token == Token));
    Session.Token.Should().Be(Token);
  }

  [Fact]
  public void OpenTheTableAsThePersonSeated()
  {
    ScriptATableOfBots();
    var cut = NamedLanding();

    Deal(cut, "Easy");

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be($"http://localhost/games/{Code}/play?playerId={Me}"));
    Session.PlayerId.Should().Be(Me);
  }

  [Fact]
  public void ShowWhyTheTableCouldNotBeSetUpAndStayOnTheLandingPage()
  {
    Api.Reject(HttpMethod.Post, PlayWithBots.Route, "TeamFull");
    var cut = NamedLanding();

    Deal(cut, "Easy");

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Contain("That team is full."));
    Navigation.Uri.Should().Be("http://localhost/");
  }

  [Fact]
  public void SayWhenTheGameCouldNotBeCreated()
  {
    Api.Reply(HttpMethod.Post, PlayWithBots.Route, System.Net.HttpStatusCode.InternalServerError);
    var cut = NamedLanding();

    Deal(cut, "Medium");

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Contain("went wrong"));
    Navigation.Uri.Should().Be("http://localhost/");
    Posts().Should().ContainSingle();
  }

  [Fact]
  public void TryAFreshCodeWhenTheServersDrawCollided()
  {
    Api.Conflict(HttpMethod.Post, PlayWithBots.Route);
    ScriptATableOfBots();
    var cut = NamedLanding();

    Deal(cut, "Easy");

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be($"http://localhost/games/{Code}/play?playerId={Me}"));
    Posts().Should().HaveCount(2, "a 409 means the random code was taken: nothing was written");
  }

  [Fact]
  public void StopAfterThreeCollidedDraws()
  {
    Api.Conflict(HttpMethod.Post, PlayWithBots.Route, times: 3);
    ScriptATableOfBots();
    var cut = NamedLanding();

    Deal(cut, "Easy");

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Contain("Couldn't create a game"));
    Navigation.Uri.Should().Be("http://localhost/");
    Posts().Should().HaveCount(3);
  }

  [Fact]
  public void SayTheTableCannotBeReachedWhenTheCallGetsNoAnswer()
  {
    Api.Unreachable(HttpMethod.Post, PlayWithBots.Route);
    var cut = NamedLanding();

    Deal(cut, "Easy");

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Contain(Hoss.Ui.GameSession.Unreachable));
    Navigation.Uri.Should().Be("http://localhost/");
  }
}
