using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.CreateGame;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Features.JoinGame;
using Hoss.Features.Rematch;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The way back to a game left by accident: the seat is remembered per browser, the landing page offers it while
/// the game is still going, and the lobby and the table ask before an in-progress game is left.
/// </summary>
public sealed class ResumeGameShould : UiTest
{
  private const int Ana = 1, Rematch = 5150;

  private const string AnasToken = "tok-ana";

  private void Remembered(int gameId = Code, int playerId = Ana, string name = "Ana", string? token = null) =>
    JSInterop.Setup<string?>("localStorage.getItem", SeatMemory.StorageKey)
      .SetResult(JsonSerializer.Serialize(new RememberedSeat(gameId, playerId, name, token), JsonSerializerOptions.Web));

  private IEnumerable<string?> TokensSentTo(string pathAndQueryStart) =>
    Api.SeatTokens.Where(r => r.PathAndQuery.StartsWith(pathAndQueryStart, StringComparison.Ordinal)).Select(r => r.Token);

  private IReadOnlyList<RememberedSeat> Written() =>
    [.. JSInterop.Invocations["localStorage.setItem"]
      .Where(i => (string?)i.Arguments[0] == SeatMemory.StorageKey)
      .Select(i => JsonSerializer.Deserialize<RememberedSeat>((string)i.Arguments[1]!, JsonSerializerOptions.Web)!)];

  private bool Forgotten() =>
    JSInterop.Invocations["localStorage.removeItem"].Any(i => (string?)i.Arguments[0] == SeatMemory.StorageKey);

  private IRenderedComponent<Home> Landing() => Render<Home>();

  private IRenderedComponent<Game> Table(GameResponse game, int playerId = Ana)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-stage]").GetAttribute("data-stage").Should().NotBeNullOrEmpty());
    return cut;
  }

  private IRenderedComponent<Lobby> LobbyAs(int playerId)
  {
    Navigation.NavigateTo($"/games/{Code}?playerId={playerId}");
    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=ready]"));
    return cut;
  }

  // The landing card

  [Fact]
  public void OfferTheGameInProgressAndGoBackToTheTable()
  {
    Remembered();
    Api.Game = AnasTurnToFollowSpades();

    var cut = Landing();

    cut.WaitForAssertion(() => cut.Find("[data-testid=resume-strip]"));
    Api.Requests.Should().Contain(r => r.PathAndQuery == $"/api/games/{Code}?playerId={Ana}");
    TextOf(cut.Find("[data-testid=resume-code]")).Should().Contain(Code.ToString());
    TextOf(cut.Find("[data-testid=resume-stage]")).Should().Be("Hand 9 · playing");
    TextOf(cut.Find("[data-testid=resume-score]")).Should().Be("US 18 · THEM 24");

    cut.Find("[data-testid=resume-game]").Click();

    Navigation.Uri.Should().Be($"http://localhost/games/{Code}/play?playerId={Ana}");
  }

  [Fact]
  public void MakeResumeTheOnlyFilledButtonAndOutlineBothTiles()
  {
    Remembered();
    Api.Game = AnasTurnToFollowSpades();

    var cut = Landing();

    cut.WaitForAssertion(() => cut.Find("[data-testid=resume-strip]"));
    cut.Find("[data-testid=resume-game]").ClassList.Should().Contain("mud-button-filled");
    foreach (var tile in new[] { "play-friends", "play-bots" })
    {
      cut.Find($"[data-testid={tile}]").ClassList.Should().Contain("outlined").And.NotContain("filled");
    }
    cut.FindAll(".mud-button-filled").Should().ContainSingle();
  }

  [Fact]
  public void CountTheScoreFromThePlayersOwnTeam()
  {
    Remembered(playerId: 2, name: "Ben");
    Api.Game = AnasTurnToFollowSpades();

    var cut = Landing();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=resume-score]")).Should().Be("US 24 · THEM 18"));
  }

  [Theory]
  [InlineData(GameStage.ReadyToDeal, "Hand 1 · dealing")]
  [InlineData(GameStage.Bidding, "Hand 1 · bidding")]
  [InlineData(GameStage.SelectingTrump, "Hand 1 · naming trump")]
  [InlineData(GameStage.Exchanging, "Hand 1 · Hoss swap")]
  public void SayWhereTheHandIs(GameStage stage, string words)
  {
    Remembered();
    Api.Game = Dealt(stage);

    var cut = Landing();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=resume-stage]")).Should().Be(words));
  }

  [Fact]
  public void GoBackToTheLobbyBeforeTheGameStarts()
  {
    Remembered();
    Api.Game = Game(Code, Player(Ana, "Ana", 0), Player(2, "Ben", 1));

    var cut = Landing();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=resume-stage]")).Should().Be("In the lobby · 2/4 seated"));
    cut.FindAll("[data-testid=resume-score]").Should().BeEmpty("nothing is scored before the first hand");
    cut.Find("[data-testid=resume-game]").Click();

    Navigation.Uri.Should().Be($"http://localhost/games/{Code}?playerId={Ana}");
  }

  [Fact]
  public void PutTheRememberedNameInTheNameField()
  {
    Remembered();
    Api.Game = AnasTurnToFollowSpades();

    var cut = Landing();

    cut.WaitForAssertion(() => cut.Find("[data-testid=resume-strip]"));
    Session.Name.Should().Be("Ana");
  }

  [Fact]
  public void ForgetAFinishedGameSilently()
  {
    Remembered();
    Api.Game = Won();

    var cut = Landing();

    cut.WaitForAssertion(() => Forgotten().Should().BeTrue());
    cut.FindAll("[data-testid=resume-strip]").Should().BeEmpty();
    cut.FindAll("[data-testid=error]").Should().BeEmpty();
  }

  [Fact]
  public void ForgetAGameThatIsGoneSilently()
  {
    Remembered();
    Api.Game = null;   // 404

    var cut = Landing();

    cut.WaitForAssertion(() => Forgotten().Should().BeTrue());
    cut.FindAll("[data-testid=resume-strip]").Should().BeEmpty();
    cut.FindAll("[data-testid=error]").Should().BeEmpty("a game that is gone is not the player's problem");
  }

  [Fact]
  public void ForgetAGameThePlayerIsNoLongerSeatedIn()
  {
    Remembered(playerId: 7, name: "Zed");
    Api.Game = AnasTurnToFollowSpades();

    var cut = Landing();

    cut.WaitForAssertion(() => Forgotten().Should().BeTrue());
    cut.FindAll("[data-testid=resume-strip]").Should().BeEmpty();
  }

  [Fact]
  public void KeepTheSeatWhenTheServerCannotSayRightNow()
  {
    Remembered();
    Api.Reply(HttpMethod.Get, $"/api/games/{Code}", System.Net.HttpStatusCode.InternalServerError);

    var cut = Landing();

    cut.WaitForState(() => Api.Requests.Count > 0);
    cut.FindAll("[data-testid=resume-strip]").Should().BeEmpty();
    Forgotten().Should().BeFalse("the game may still be going");
  }

  [Fact]
  public void ForgetTheGameOnForgetIt()
  {
    Remembered();
    Api.Game = AnasTurnToFollowSpades();
    var cut = Landing();
    cut.WaitForAssertion(() => cut.Find("[data-testid=resume-strip]"));

    cut.Find("[data-testid=forget-game]").Click();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=resume-strip]").Should().BeEmpty());
    Forgotten().Should().BeTrue();
    Navigation.Uri.Should().Be("http://localhost/");
  }

  [Fact]
  public void AskNothingWithoutARememberedGame()
  {
    var cut = Render<Home>();

    cut.WaitForAssertion(() => JSInterop.Invocations["localStorage.getItem"].Should().NotBeEmpty());
    cut.FindAll("[data-testid=resume-strip]").Should().BeEmpty();
    Api.Requests.Should().BeEmpty();
  }

  // The strip (owner: a slim band under the logo, not a card on top of it)

  [Fact]
  public void ShowTheWayBackUnderTheLogoAndTheTagline()
  {
    Remembered();
    Api.Game = AnasTurnToFollowSpades();

    var cut = Landing();

    cut.WaitForAssertion(() => cut.Find("[data-testid=resume-strip]"));
    var column = cut.Find(".landing").Children.Select(e => e.ClassList.Contains("logo") ? "logo"
      : e.ClassList.Contains("tagline") ? "tagline"
      : e.GetAttribute("data-testid") == "resume-strip" ? "strip"
      : e.ClassList.Contains("fan") ? "fan"
      : e.ClassList.Contains("form") ? "form" : null).OfType<string>();
    column.Should().Equal(["logo", "tagline", "strip", "fan", "form"], "the logo keeps the top and the fan, the name and the tiles keep their places");
  }

  [Fact]
  public void NameTheStripsForgetButton()
  {
    Remembered();
    Api.Game = AnasTurnToFollowSpades();

    var cut = Landing();

    cut.WaitForAssertion(() => cut.Find("[data-testid=forget-game]").GetAttribute("aria-label").Should().Be($"Forget game {Code}"));
  }

  // Asking before a new game while one is going (owner)

  private IRenderedComponent<Home> LandingWithAGameGoing(bool learn = false)
  {
    if (learn)
      Flags.Set(new Dictionary<string, bool> { [HossFeatures.LearnMode] = true });
    Remembered(token: AnasToken);
    Api.Game = AnasTurnToFollowSpades();
    var cut = Landing();
    cut.WaitForAssertion(() => cut.Find("[data-testid=resume-strip]"));
    Api.Requests.Clear();
    return cut;
  }

  [Theory]
  [InlineData("play-friends")]
  [InlineData("play-bots")]
  [InlineData("show-join")]
  [InlineData("learn-to-play")]
  public void AskBeforeAnyWayIntoANewGame(string tile)
  {
    var cut = LandingWithAGameGoing(learn: true);

    cut.Find($"[data-testid={tile}]").Click();

    var ask = cut.WaitForElement("[data-testid=resume-ask]");
    TextOf(cut.Find("[data-testid=resume-ask-title]")).Should().Be($"You're still in game {Code}");
    TextOf(cut.Find("[data-testid=resume-ask-resume]")).Should().Be("RESUME");
    TextOf(cut.Find("[data-testid=resume-ask-new]")).Should().Be("START NEW");
    ask.GetAttribute("role").Should().Be("alertdialog");
    Api.Requests.Should().BeEmpty("nothing starts before the player answers");
    cut.FindAll("[data-testid=bot-level-sheet]").Should().BeEmpty();
    cut.FindAll("#code").Should().BeEmpty();
    Navigation.Uri.Should().Be("http://localhost/");
  }

  [Fact]
  public void GoBackToTheTableOnResume()
  {
    var cut = LandingWithAGameGoing();
    cut.Find("[data-testid=play-friends]").Click();

    cut.WaitForElement("[data-testid=resume-ask-resume]").Click();

    Navigation.Uri.Should().Be($"http://localhost/games/{Code}/play?playerId={Ana}");
    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
  }

  [Fact]
  public void KeepEverythingAsItWasWhenTheQuestionIsWaved()
  {
    var cut = LandingWithAGameGoing();
    cut.Find("[data-testid=play-friends]").Click();

    cut.WaitForElement("[data-testid=resume-ask]").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=resume-ask]").Should().BeEmpty());
    cut.Find("[data-testid=resume-strip]");
    Api.Requests.Should().BeEmpty();
    Navigation.Uri.Should().Be("http://localhost/");
  }

  [Fact]
  public void StartTheNewTableWithFriendsOnStartNewAndRememberItInstead()
  {
    const int friends = 555002;
    var cut = LandingWithAGameGoing();
    Api.Reply(HttpMethod.Post, "/api/games", new CreateGameResponse(friends));
    Api.Reply(HttpMethod.Post, $"/api/games/{friends}/players", new JoinGameResponse(friends, Ana, Team.NorthSouth, 0, "tok-new"));
    cut.Find("[data-testid=play-friends]").Click();

    cut.WaitForElement("[data-testid=resume-ask-new]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be($"http://localhost/games/{friends}?playerId={Ana}"));
    Written().Should().Equal(new RememberedSeat(friends, Ana, "Ana", "tok-new"));
  }

  [Fact]
  public void AskTheBotsLevelOnStartNew()
  {
    var cut = LandingWithAGameGoing();
    cut.Find("[data-testid=play-bots]").Click();

    cut.WaitForElement("[data-testid=resume-ask-new]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=bot-level-Easy]"));
    cut.FindAll("[data-testid=resume-ask]").Should().BeEmpty();
  }

  [Fact]
  public void OpenTheCodeFieldOnStartNew()
  {
    var cut = LandingWithAGameGoing();
    cut.Find("[data-testid=show-join]").Click();

    cut.WaitForElement("[data-testid=resume-ask-new]").Click();

    cut.WaitForAssertion(() => cut.Find("#code"));
    cut.FindAll("[data-testid=resume-ask]").Should().BeEmpty();
  }

  [Fact]
  public void StartTheLessonOnStartNew()
  {
    var cut = LandingWithAGameGoing(learn: true);
    cut.Find("[data-testid=learn-to-play]").Click();

    cut.WaitForElement("[data-testid=resume-ask-new]").Click();

    cut.WaitForAssertion(() => Api.Requests.Should().Contain(r => r.Method == HttpMethod.Post && r.PathAndQuery == "/api/games"));
  }

  [Fact]
  public void AskWithTheLeaveQuestionsLook()
  {
    var cut = LandingWithAGameGoing();

    cut.Find("[data-testid=play-friends]").Click();

    cut.WaitForElement("[data-testid=resume-ask]").ClassList.Should().Contain("ask", "the same question component as Leave game");
  }

  // Remembering the seat

  [Fact]
  public void RememberTheSeatTakenInTheLobby()
  {
    Api.Game = Game(Code);
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players", new JoinGameResponse(Code, Ana, Team.NorthSouth, 0, AnasToken));
    Session.Name = "Ana";
    Navigation.NavigateTo($"/games/{Code}");
    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=join-NorthSouth]"));
    Written().Should().BeEmpty("a spectator has no seat to remember");

    Api.Game = Game(Code, Player(Ana, "Ana", 0));
    cut.Find("[data-testid=join-NorthSouth]").Click();

    cut.WaitForAssertion(() => Written().Should().Contain(new RememberedSeat(Code, Ana, "Ana", AnasToken)));
  }

  [Fact]
  public void RememberTheSeatAtATableOfBots()
  {
    const int bots = 777001;
    Api.Reply(HttpMethod.Post, "/api/games", new CreateGameResponse(bots));
    Api.Reply(HttpMethod.Post, $"/api/games/{bots}/players", new JoinGameResponse(bots, Ana, Team.NorthSouth, 0, AnasToken));
    Api.Reply(HttpMethod.Post, $"/api/games/{bots}/players/{Ana}/bots", new { gameId = bots, playerId = 2, team = "NorthSouth", seat = 2, name = "Ada", level = "Easy" });
    Api.Reply(HttpMethod.Post, $"/api/games/{bots}/players/{Ana}/ready", new { gameId = bots, playerId = Ana });
    Api.Game = Game(bots, Player(Ana, "Ana", 0));
    var cut = Render<Home>();
    cut.Find("input[placeholder='Your name']").Input("Ana");

    cut.Find("[data-testid=play-bots]").Click();
    cut.Find("[data-testid=bot-level-Easy]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().EndWith($"/games/{bots}/play?playerId={Ana}"));
    Written().Should().Contain(new RememberedSeat(bots, Ana, "Ana", AnasToken));
    TokensSentTo($"/api/games/{bots}/players/{Ana}/ready").Should().Equal(AnasToken);
  }

  [Fact]
  public void RememberTheSeatWhenOpeningTheTable()
  {
    Table(AnasTurnToFollowSpades());

    Written().Should().Equal(new RememberedSeat(Code, Ana, "Ana"));
  }

  [Fact]
  public void NotRememberAFinishedTable()
  {
    Table(Won());

    Written().Should().BeEmpty();
  }

  [Fact]
  public void RememberTheRematchInstead()
  {
    Remembered(token: AnasToken);
    var cut = Table(Won());
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players/{Ana}/rematch", new RematchResponse(Code, Rematch));

    cut.Find("[data-testid=play-again]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().EndWith($"/games/{Rematch}?playerId={Ana}"));
    Written().Should().Equal([new RememberedSeat(Rematch, Ana, "Ana", AnasToken)], "the rematch seat opens with the same token");
  }

  // The seat's token (docs/decisions/0005-seat-tokens.md)

  [Fact]
  public void SendTheTokenFromTheJoinWithEveryCallOfTheSeat()
  {
    Api.Game = Game(Code);
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players", new JoinGameResponse(Code, Ana, Team.NorthSouth, 0, AnasToken));
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players/{Ana}/ready", new { gameId = Code, playerId = Ana });
    Session.Name = "Ana";
    Navigation.NavigateTo($"/games/{Code}");
    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=join-NorthSouth]"));
    Api.Game = Game(Code, Player(Ana, "Ana", 0));
    cut.Find("[data-testid=join-NorthSouth]").Click();
    cut.WaitForAssertion(() => cut.Find("[data-testid=ready]"));

    cut.Find("[data-testid=ready]").Click();

    cut.WaitForAssertion(() => TokensSentTo($"/api/games/{Code}/players/{Ana}/ready").Should().Equal(AnasToken));
    TokensSentTo($"/api/games/{Code}?playerId={Ana}").Should().NotBeEmpty().And.OnlyContain(t => t == AnasToken);
  }

  [Fact]
  public void SendTheRememberedTokenWhenTheTableOpensAfterAReload()
  {
    Remembered(token: AnasToken);
    Table(AnasTurnToFollowSpades());

    TokensSentTo($"/api/games/{Code}?playerId={Ana}").Should().NotBeEmpty().And.OnlyContain(t => t == AnasToken);
    Written().Should().Equal(new RememberedSeat(Code, Ana, "Ana", AnasToken));
  }

  [Fact]
  public void LookAtTheRememberedGameWithItsToken()
  {
    Remembered(token: AnasToken);
    Api.Game = AnasTurnToFollowSpades();

    var cut = Landing();

    cut.WaitForAssertion(() => cut.Find("[data-testid=resume-strip]"));
    TokensSentTo($"/api/games/{Code}?playerId={Ana}").Should().Equal(AnasToken);
  }

  [Fact]
  public void ResumeASeatRememberedBeforeSeatTokensWithoutOne()
  {
    Remembered();
    Api.Game = AnasTurnToFollowSpades();
    var landing = Landing();
    landing.WaitForAssertion(() => landing.Find("[data-testid=resume-strip]"));

    Table(AnasTurnToFollowSpades());

    Api.SeatTokens.Should().NotBeEmpty().And.OnlyContain(r => r.Token == null);
  }

  [Fact]
  public void NotSendAnotherSeatsRememberedToken()
  {
    Remembered(playerId: 2, name: "Ben", token: "tok-ben");

    Table(AnasTurnToFollowSpades());

    Api.SeatTokens.Should().NotBeEmpty().And.OnlyContain(r => r.Token == null);
  }

  // Guarding the way out

  [Fact]
  public void AskBeforeLeavingATableInProgress()
  {
    var cut = Table(AnasTurnToFollowSpades());
    cut.FindAll("[data-testid=leave-guard]").Should().BeEmpty();

    cut.InvokeAsync(() => Navigation.NavigateTo("/"));

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=leave-guard]")).Should().Contain("Leave the game? You can come back from the home page."));
    Navigation.Uri.Should().EndWith($"/games/{Code}/play?playerId={Ana}");
  }

  [Fact]
  public void LeaveWhenThePlayerSaysSo()
  {
    var cut = Table(AnasTurnToFollowSpades());
    cut.InvokeAsync(() => Navigation.NavigateTo("/"));
    cut.WaitForAssertion(() => cut.Find("[data-testid=leave-guard]"));

    cut.Find("[data-testid=leave-guard-confirm]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be("http://localhost/"));
  }

  [Fact]
  public void StayWhenThePlayerSaysSo()
  {
    var cut = Table(AnasTurnToFollowSpades());
    cut.InvokeAsync(() => Navigation.NavigateTo("/"));
    cut.WaitForAssertion(() => cut.Find("[data-testid=leave-guard]"));

    cut.Find("[data-testid=leave-guard-stay]").Click();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=leave-guard]").Should().BeEmpty());
    Navigation.Uri.Should().EndWith($"/games/{Code}/play?playerId={Ana}");
  }

  [Fact]
  public void AskForTheBrowsersOwnPromptOnClosingTheTab()
  {
    Table(AnasTurnToFollowSpades());

    JSInterop.Invocations.Should().Contain(i => i.Identifier.Contains("enableNavigationPrompt"),
      "the browser asks before the tab closes or the page is left");
  }

  [Fact]
  public void NeverAskAfterTheGameIsFinished()
  {
    var cut = Table(Won());

    cut.InvokeAsync(() => Navigation.NavigateTo("/"));

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be("http://localhost/"));
    cut.FindAll("[data-testid=leave-guard]").Should().BeEmpty();
  }

  [Fact]
  public void NotAskASpectator()
  {
    Api.Game = AnasTurnToFollowSpades();
    Navigation.NavigateTo($"/games/{Code}/play");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));

    cut.InvokeAsync(() => Navigation.NavigateTo("/"));

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be("http://localhost/"));
  }

  [Fact]
  public void AskBeforeLeavingTheLobbyOnceSeated()
  {
    Api.Game = Game(Code, Player(Ana, "Ana", 0));
    var cut = LobbyAs(Ana);

    cut.InvokeAsync(() => Navigation.NavigateTo("/"));

    cut.WaitForAssertion(() => cut.Find("[data-testid=leave-guard]"));
    Navigation.Uri.Should().EndWith($"/games/{Code}?playerId={Ana}");
  }

  [Fact]
  public void LetTheLobbyMoveOnToItsOwnTable()
  {
    Api.Game = Game(Code, Player(Ana, "Ana", 0));
    var cut = LobbyAs(Ana);

    cut.InvokeAsync(() => Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}"));

    cut.WaitForAssertion(() => Navigation.Uri.Should().EndWith($"/games/{Code}/play?playerId={Ana}"));
    cut.FindAll("[data-testid=leave-guard]").Should().BeEmpty();
  }
}
