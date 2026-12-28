using Hoss.Domain;
using Hoss.Features.JoinGame;
using Hoss.Features.ReadyUp;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

public sealed class LobbyShould : UiTest
{
  private const int Code = 4242;

  private IRenderedComponent<Lobby> Open(int? playerId = null)
  {
    Navigation.NavigateTo(playerId is { } id ? $"/games/{Code}?playerId={id}" : $"/games/{Code}");
    return Render<Lobby>(p => p.Add(l => l.GameId, Code));
  }

  [Fact]
  public void ShowThePlayersByTeam()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Bob", 1), Player(3, "Carol", 2));

    var cut = Open();

    cut.WaitForAssertion(() =>
    {
      cut.Find("[data-testid=team-NorthSouth]").TextContent.Should().Contain("Alice").And.Contain("Carol").And.NotContain("Bob");
      cut.Find("[data-testid=team-EastWest]").TextContent.Should().Contain("Bob").And.Contain("Empty seat");
    });
    cut.Find("[data-testid=status]").TextContent.Should().Contain("3/4");
  }

  [Fact]
  public void ShowAPlayerWhoSatDownWhileThePageWasStillJoiningTheLiveUpdates()
  {
    // The page reads the lobby, then joins the hub; a join committed in between is never pushed to it.
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Hub.WhileJoining = () => Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Bob", 1));

    var cut = Open();

    cut.WaitForAssertion(() => cut.Find("[data-testid=team-EastWest]").TextContent.Should().Contain("Bob"));
  }

  [Fact]
  public void NameEachTeamByItsPlayersBeforeTheViewerSits()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Carol", 2));

    var cut = Open();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=team-NorthSouth] [data-testid=team-name]")).Should().Be("TEAM ALICE & CAROL"));
    TextOf(cut.Find("[data-testid=team-EastWest] [data-testid=team-name]")).Should().Be("OPEN TEAM");
    cut.Find("[data-testid=lobby]").TextContent.Should().NotContain("NORTH").And.NotContain("WEST");
  }

  [Fact]
  public void NameATeamWithOnePlayerByThatPlayer()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Bob", 1));

    var cut = Open();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=team-EastWest] [data-testid=team-name]")).Should().Be("TEAM BOB"));
  }

  [Fact]
  public void CallTheViewersTeamUsAndListItFirst()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Bob", 1), Player(3, "Carol", 2));

    var cut = Open(playerId: 2);

    cut.WaitForAssertion(() => cut.FindAll(".team-panel").Select(t => t.GetAttribute("data-testid"))
      .Should().Equal("team-EastWest", "team-NorthSouth"));
    TextOf(cut.Find("[data-testid=team-EastWest] [data-testid=team-name]")).Should().Be("US");
    TextOf(cut.Find("[data-testid=team-NorthSouth] [data-testid=team-name]")).Should().Be("THEM");
    cut.Find("[data-testid=lobby]").TextContent.Should().NotContain("NORTH").And.NotContain("WEST");
  }

  [Fact]
  public void LabelTheNameFieldBeforeSitting()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));

    var cut = Open();

    cut.WaitForAssertion(() => cut.Find("label[for=lobby-name]").TextContent.Should().Be("YOUR NAME"));
    cut.Find("input#lobby-name").GetAttribute("placeholder").Should().Be("Your name");
  }

  [Fact]
  public void OfferAJoinButtonOnlyForATeamWithAFreeSeat()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Carol", 2), Player(3, "Bob", 1));
    Session.Name = "Dave";

    var cut = Open();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=join-EastWest]").Should().ContainSingle());
    cut.FindAll("[data-testid=join-NorthSouth]").Should().BeEmpty();
  }

  [Fact]
  public void WaitForANameBeforeJoining()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));

    var cut = Open();

    cut.WaitForAssertion(() => cut.Find("[data-testid=join-EastWest]").HasAttribute("disabled").Should().BeTrue());
    cut.Find("input[placeholder='Your name']").Input("Bob");
    cut.Find("[data-testid=join-EastWest]").HasAttribute("disabled").Should().BeFalse();
  }

  [Fact]
  public void SeatThePlayerOnTheTeamTheyJoin()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players", new JoinGameResponse(Code, 2, Team.EastWest, 1, "tok-bob"));
    Session.Name = "Bob";
    var cut = Open();
    cut.WaitForAssertion(() => cut.Find("[data-testid=join-EastWest]"));

    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Bob", 1));
    cut.Find("[data-testid=join-EastWest]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=seat-1]").TextContent.Should().Contain("Bob (you)"));
    Api.BodyOf<JoinGame>(HttpMethod.Post, $"/api/games/{Code}/players").Should().Be(new JoinGame("Bob", Team.EastWest));
    Navigation.Uri.Should().EndWith($"/games/{Code}?playerId=2", "the seat survives a refresh");
    cut.FindAll("[data-testid^=join-]").Should().BeEmpty();
    cut.Find("[data-testid=ready]").TextContent.Should().Contain("I'm ready");
  }

  [Fact]
  public void ReadyThePlayerUp()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players/1/ready", new ReadyUpResponse(Code, 1, false));
    var cut = Open(playerId: 1);
    cut.WaitForAssertion(() => cut.Find("[data-testid=ready]"));

    Api.Game = Game(Code, Player(1, "Alice", 0, ready: true));
    cut.Find("[data-testid=ready]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=seat-0] [data-testid=ready-chip]").TextContent.Should().Contain("Ready"));
    cut.Find("[data-testid=ready]").HasAttribute("disabled").Should().BeTrue();
    Api.Requests.Should().Contain(r => r.Method == HttpMethod.Post && r.PathAndQuery == $"/api/games/{Code}/players/1/ready");
  }

  [Fact]
  public void SayWhenEveryoneIsReady()
  {
    Api.Game = Game(Code,
      Player(1, "Alice", 0, ready: true), Player(2, "Bob", 1, ready: true),
      Player(3, "Carol", 2, ready: true), Player(4, "Dave", 3, ready: true));

    var cut = Open(playerId: 4);

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").TextContent.Should().Be("Everyone's ready!"));
  }

  [Fact]
  public void ShowTheRejectionInThePlayersWords()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Api.Reject(HttpMethod.Post, $"/api/games/{Code}/players", nameof(PlayerNameTaken));
    Session.Name = "alice";
    var cut = Open();
    cut.WaitForAssertion(() => cut.Find("[data-testid=join-NorthSouth]"));

    cut.Find("[data-testid=join-NorthSouth]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Contain("already has that name"));
    Navigation.Uri.Should().EndWith($"/games/{Code}");
  }

  [Fact]
  public void SayWhenThereIsNoSuchGame()
  {
    var cut = Open();

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Contain($"no game {Code}"));
  }

  [Fact]
  public void ListenForChangesToThisGameAndReadItAsThisPlayer()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));

    var cut = Open(playerId: 1);

    cut.WaitForAssertion(() => Hub.Connections.Should().Equal(Code));
    Api.Requests.Should().Contain(r => r.PathAndQuery == $"/api/games/{Code}?playerId=1");
  }

  [Fact]
  public void KeepListeningAfterSittingDown()
  {
    Api.Game = Game(Code);
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players", new JoinGameResponse(Code, 1, Team.NorthSouth, 0, "tok-alice"));
    Session.Name = "Alice";
    var cut = Open();
    cut.WaitForAssertion(() => cut.Find("[data-testid=join-NorthSouth]"));

    Api.Game = Game(Code, Player(1, "Alice", 0));
    cut.Find("[data-testid=join-NorthSouth]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().EndWith("?playerId=1"));
    Hub.Connections.Should().Equal([Code], "the group is per game; sitting down needs no new connection");
  }

  [Fact]
  public async Task ReReadTheGameWhenTheHubSaysItChanged()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    var cut = Open(playerId: 1);
    cut.WaitForAssertion(() => cut.Find("[data-testid=team-NorthSouth]").TextContent.Should().Contain("Alice"));

    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Bob", 1));
    await cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => cut.Find("[data-testid=team-EastWest]").TextContent.Should().Contain("Bob"));
  }

  [Fact]
  public void TakeEveryoneToTheTableOnceTheGameStarts()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0, ready: true)) with { Stage = GameStage.ReadyToDeal };

    Open(playerId: 1);

    Navigation.Uri.Should().EndWith($"/games/{Code}/play?playerId=1");
    Started.Take(Code).Should().BeTrue("the table then shows who plays with whom first");
  }

  [Fact]
  public async Task MoveToTheTableWhenTheHubSaysTheGameStarted()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0, ready: true));
    var cut = Open(playerId: 1);
    cut.WaitForAssertion(() => cut.Find("[data-testid=ready]"));

    Api.Game = Api.Game with { Stage = GameStage.ReadyToDeal };
    await cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => Navigation.Uri.Should().EndWith($"/games/{Code}/play?playerId=1"));
    await DisposeComponentsAsync();
    Hub.Disconnected.Should().BeFalse("the table takes over the live connection");
  }

  [Fact]
  public async Task StopListeningWhenLeft()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    var cut = Open(playerId: 1);
    cut.WaitForAssertion(() => Hub.Connections.Should().ContainSingle());

    await DisposeComponentsAsync();

    Hub.Disconnected.Should().BeTrue();
  }
}
