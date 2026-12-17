using Hoss.Domain;
using Hoss.Features.CreateGame;
using Hoss.Features.JoinGame;
using Hoss.Features.PlayWithBots;
using Hoss.Ui;
using Hoss.Ui.Layout;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests;

/// <summary>
/// What this device remembers about how its player plays (owner, landing 2 and 3 of 5): the name it last played under
/// (<c>hoss-name</c>, prefilled and still editable) and its last way in (<c>hoss-way-in</c>: bots, friends or joined),
/// and the usage events that tell the ways in apart (JoinByCode is in JoinByCodeShould): InviteOpened, AppVisit and the
/// LastWay* events, each at most once a visit. No ids, no text.
/// </summary>
public sealed class WaysInShould : UiTest
{
  private const int Code = 654321;

  private void Stored(string key, string value) => JSInterop.Setup<string?>("localStorage.getItem", key).SetResult(value);

  private IEnumerable<string?> Written(string key) =>
    JSInterop.Invocations["localStorage.setItem"].Where(i => (string?)i.Arguments[0] == key).Select(i => (string?)i.Arguments[1]);

  [Fact]
  public void PrefillTheNameThisDevicePlayedUnderLast()
  {
    Stored(PlayerMemory.NameKey, "Dee");

    var cut = Render<Home>();

    cut.WaitForElement("[data-testid=greeting]").Click();   // the greeting stands for the field (GreetingShould)
    cut.WaitForAssertion(() => cut.Find("input#name").GetAttribute("value").Should().Be("Dee"));
  }

  [Fact]
  public void LetThePrefilledNameBeChanged()
  {
    Stored(PlayerMemory.NameKey, "Dee");
    var cut = Render<Home>();
    cut.WaitForElement("[data-testid=greeting]").Click();
    cut.WaitForAssertion(() => cut.Find("input#name").GetAttribute("value").Should().Be("Dee"));

    cut.Find("input#name").Input("Deedee");

    Session.Name.Should().Be("Deedee");
  }

  [Fact]
  public void LeaveTheNameEmptyWhenTheDeviceHasNone()
  {
    var cut = Render<Home>();

    cut.Find("input#name").GetAttribute("value").Should().BeNullOrEmpty();
  }

  [Fact]
  public void RememberTheNameAndFriendsAfterPlayWithFriends()
  {
    Api.Reply(HttpMethod.Post, "/api/games", new CreateGameResponse(Code));
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players", new JoinGameResponse(Code, 1, Team.NorthSouth, 0, "tok"));
    Api.Game = Game(Code, Player(1, "Ana", 0));
    var cut = Render<Home>();
    cut.Find("input#name").Input("Ana");

    cut.Find("[data-testid=play-friends]").Click();

    cut.WaitForAssertion(() => Written(PlayerMemory.WayInKey).Should().Equal("friends"));
    Written(PlayerMemory.NameKey).Should().Equal("Ana");
  }

  [Fact]
  public void RememberBotsAfterPlayWithBots()
  {
    Api.Reply(HttpMethod.Post, PlayWithBots.Route, new JoinGameResponse(Code, 1, Team.NorthSouth, 0, "tok"));
    Api.Game = Game(Code, Player(1, "Ana", 0));
    var cut = Render<Home>();
    cut.Find("input#name").Input("Ana");
    cut.Find("[data-testid=play-bots]").Click();

    cut.WaitForElement("[data-testid=bot-level-Easy]").Click();

    cut.WaitForAssertion(() => Written(PlayerMemory.WayInKey).Should().Equal("bots"));
    Written(PlayerMemory.NameKey).Should().Equal("Ana");
  }

  [Fact]
  public void RememberJoinedAfterSittingDownInALobby()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players", new JoinGameResponse(Code, 2, Team.EastWest, 1, "tok"));
    Session.Name = "Bob";
    Navigation.NavigateTo($"/games/{Code}");
    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code));
    cut.WaitForElement("[data-testid=join-EastWest]");

    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Bob", 1));
    cut.Find("[data-testid=join-EastWest]").Click();

    cut.WaitForAssertion(() => Written(PlayerMemory.WayInKey).Should().Equal("joined"));
    Written(PlayerMemory.NameKey).Should().Equal("Bob");
  }

  [Fact]
  public void PrefillTheLobbysNameFieldToo()
  {
    Stored(PlayerMemory.NameKey, "Dee");
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Navigation.NavigateTo($"/games/{Code}");

    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code));

    cut.WaitForAssertion(() => cut.Find("input#lobby-name").GetAttribute("value").Should().Be("Dee"));
  }

  [Theory]
  [InlineData("bots", "LastWayBots")]
  [InlineData("friends", "LastWayFriends")]
  [InlineData("joined", "LastWayJoined")]
  public void ReportHowThisDeviceCameInLastTime(string stored, string usage)
  {
    Stored(PlayerMemory.WayInKey, stored);

    var cut = Render<VisitKeeper>();

    cut.WaitForAssertion(() => Api.Usage.Should().Equal((usage, null)));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("somewhere")]
  public void ReportNoLastWayWhenTheDeviceHasNone(string? stored)
  {
    Stored(PlayerMemory.WayInKey, stored!);

    Render<VisitKeeper>();

    Api.Usage.Should().BeEmpty();
  }

  [Fact]
  public void ReportTheLastWayOnceAVisit()
  {
    Stored(PlayerMemory.WayInKey, "bots");

    var first = Render<VisitKeeper>();
    first.WaitForAssertion(() => Api.Usage.Should().HaveCount(1));
    Render<VisitKeeper>();

    Api.Usage.Should().Equal(("LastWayBots", null));
  }

  [Fact]
  public void ReportAVisitInTheApp()
  {
    Services.AddSingleton(new Sharing((_, _) => Task.CompletedTask));   // the app: the host's share sheet

    var cut = Render<VisitKeeper>();

    cut.WaitForAssertion(() => Api.Usage.Should().Equal(("AppVisit", null)));
  }

  [Fact]
  public void ReportNoAppVisitOnTheWeb()
  {
    Render<VisitKeeper>();

    Api.Usage.Should().BeEmpty();
  }

  [Fact]
  public void ReportAnInviteOpenedWhenTheVisitBeganOnALobbyAndNobodyIsSeated()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Navigation.NavigateTo($"/games/{Code}");
    Render<VisitKeeper>();

    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code));

    cut.WaitForAssertion(() => Api.Usage.Should().Equal(("InviteOpened", null)));
  }

  [Fact]
  public void ReportNoInviteWhenTheVisitBeganOnTheLandingPage()
  {
    Render<VisitKeeper>();
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Navigation.NavigateTo($"/games/{Code}");

    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code));

    cut.WaitForElement("[data-testid=game-code]");
    Api.Usage.Should().BeEmpty();
  }

  [Fact]
  public void ReportNoInviteForAPlayerSeatedInTheLobby()
  {
    Stored(SeatMemory.StorageKey, System.Text.Json.JsonSerializer.Serialize(
      new RememberedSeat(Code, 1, "Alice", "tok"), System.Text.Json.JsonSerializerOptions.Web));
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Navigation.NavigateTo($"/games/{Code}?playerId=1");
    Render<VisitKeeper>();

    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code));

    cut.WaitForElement("[data-testid=game-code]");
    Api.Usage.Should().BeEmpty();
  }
}
