using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.CreateGame;
using Hoss.Features.JoinGame;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// PLAY WITH FRIENDS opens a table and seats the host on the US team straight away (the existing create and join
/// calls), then opens the lobby, where the code and the invite are.
/// </summary>
public sealed class PlayWithFriendsShould : UiTest
{
  private const int Code = 555001;
  private const int Host = 1;
  private const string HostToken = "tok-host";

  private void ScriptATable()
  {
    Api.Reply(HttpMethod.Post, "/api/games", new CreateGameResponse(Code));
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players", new JoinGameResponse(Code, Host, Team.NorthSouth, 0, HostToken));
    Api.Game = Game(Code, Player(Host, "Alice", 0));
  }

  private IRenderedComponent<Home> Tapped()
  {
    var cut = Render<Home>();
    cut.Find("input[placeholder='Your name']").Input("Alice");
    cut.Find("[data-testid=play-friends]").Click();
    return cut;
  }

  private List<(string Path, string? Body)> Posts() =>
    Api.Requests.Where(r => r.Method == HttpMethod.Post).Select(r => (r.PathAndQuery, r.Body)).ToList();

  [Fact]
  public void CreateTheTableThenSeatTheHostOnTheirOwnTeam()
  {
    ScriptATable();

    var cut = Tapped();

    cut.WaitForAssertion(() => Posts().Should().HaveCount(2));
    Posts().Select(p => p.Path).Should().Equal("/api/games", $"/api/games/{Code}/players");
    using var join = JsonDocument.Parse(Posts()[1].Body!);
    join.RootElement.GetProperty("name").GetString().Should().Be("Alice");
    join.RootElement.GetProperty("team").GetString().Should().Be("NorthSouth");
  }

  [Fact]
  public void OpenTheLobbyAsTheSeatedHost()
  {
    ScriptATable();

    var cut = Tapped();

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be($"http://localhost/games/{Code}?playerId={Host}"));
    Session.PlayerId.Should().Be(Host);
  }

  [Fact]
  public void RememberTheHostsSeat()
  {
    ScriptATable();

    var cut = Tapped();

    cut.WaitForAssertion(() => JSInterop.Invocations["localStorage.setItem"]
      .Where(i => (string?)i.Arguments[0] == SeatMemory.StorageKey)
      .Select(i => JsonSerializer.Deserialize<RememberedSeat>((string)i.Arguments[1]!, JsonSerializerOptions.Web))
      .Should().Contain(new RememberedSeat(Code, Host, "Alice", HostToken)));
  }

  [Fact]
  public void StayOnTheLandingPageWhenTheSeatCouldNotBeTaken()
  {
    ScriptATable();
    Api.Reject(HttpMethod.Post, $"/api/games/{Code}/players", "TeamFull");

    var cut = Tapped();

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Contain("That team is full."));
    Navigation.Uri.Should().Be("http://localhost/");
  }
}
