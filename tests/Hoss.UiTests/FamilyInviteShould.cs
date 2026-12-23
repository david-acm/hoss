using System.Text.Json;
using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.CreateGame;
using Hoss.Features.GetGame;
using Hoss.Features.JoinGame;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// "Play with your family" on the game-won screen (#304, flag <c>FamilyInvite</c>): after a game played with bots, one
/// quiet line under PLAY AGAIN and HOME starts a new friends table (the PLAY WITH FRIENDS flow, no new endpoint) and
/// opens its lobby, where the code and INVITE / COPY LINK are. Never after a friends game: PLAY AGAIN covers that table.
/// </summary>
public sealed class FamilyInviteShould : UiTest
{
  private const int Ana = 1, NewTable = 731904, NewSeat = 1;
  private const string NewToken = "tok-family";
  private const string Line = "[data-testid=family-invite]";

  /// <summary>Ana and three bots: the game PLAY WITH BOTS starts (or a lobby filled with + ADD BOT).</summary>
  private static GameResponse BotsGame(Team winner = Team.NorthSouth) => Won(winner) with
  {
    Players = [.. Won(winner).Players.Select(p => p.PlayerId == Ana ? p : p with { Bot = BotLevel.Medium })],
  };

  private void FlagOn(bool on = true, bool spanish = false) =>
    Flags.Set(new Dictionary<string, bool> { ["FamilyInvite"] = on, ["Spanish"] = spanish });

  private IRenderedComponent<Game> Open(GameResponse game, int? playerId = Ana, Words? words = null)
  {
    Api.Game = game;
    Navigation.NavigateTo(playerId is { } id ? $"/games/{Code}/play?playerId={id}" : $"/games/{Code}/play");
    var cut = words is null
      ? Render<Game>(p => p.Add(g => g.GameId, Code))
      : Render<Game>(p => p.AddCascadingValue(words).Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game-won]").Should().NotBeNull());
    return cut;
  }

  private void ScriptTheNewTable()
  {
    Api.Reply(HttpMethod.Post, "/api/games", new CreateGameResponse(NewTable));
    Api.Reply(HttpMethod.Post, $"/api/games/{NewTable}/players", new JoinGameResponse(NewTable, NewSeat, Team.NorthSouth, 0, NewToken));
    Api.Reply(HttpMethod.Post, "/api/usage", System.Net.HttpStatusCode.NoContent);
  }

  [Theory]
  [InlineData(Team.NorthSouth)]
  [InlineData(Team.EastWest)]
  public void OfferTheFamilyLineUnderPlayAgainAndHomeAfterABotsGame(Team winner)
  {
    FlagOn();

    var cut = Open(BotsGame(winner));

    TextOf(cut.Find(Line)).Should().Be("Play with your family");
    cut.FindAll(".actions button").Select(b => b.GetAttribute("data-testid")).Should().Equal("play-again", "home");
    cut.FindAll($".actions {Line}").Should().BeEmpty("the line sits under the two buttons, not beside them");
    cut.FindAll("[data-testid=family-invite-error]").Should().BeEmpty("nothing has failed");
  }

  [Fact]
  public void SayItInSpanish()
  {
    FlagOn(spanish: true);

    var cut = Open(BotsGame(), words: Words.Spanish);

    TextOf(cut.Find(Line)).Should().Be("Juega con tu familia");
  }

  [Fact]
  public void LeaveItOutAfterAFriendsGame()
  {
    FlagOn();

    var cut = Open(Won());

    cut.FindAll(Line).Should().BeEmpty();
  }

  [Fact]
  public void LeaveItOutAfterAFriendsGameWithOneBotAdded()
  {
    FlagOn();

    var cut = Open(Won() with { Players = [.. Four.Select(p => p.Seat == 3 ? p with { Bot = BotLevel.Easy } : p)] });

    cut.FindAll(Line).Should().BeEmpty();
  }

  // A friend who left and was replaced by a stand-in bot still makes it a friends table.
  [Fact]
  public void LeaveItOutWhenABotStoodInForAFriendWhoLeft()
  {
    FlagOn();
    var game = BotsGame();

    var cut = Open(game with { Players = [.. game.Players.Select(p => p.Seat == 2 ? p with { Left = true } : p)] });

    cut.FindAll(Line).Should().BeEmpty();
  }

  [Fact]
  public void LeaveItOutWhenTheFlagIsOff()
  {
    FlagOn(on: false);

    var cut = Open(BotsGame());

    cut.FindAll(Line).Should().BeEmpty();
  }

  [Fact]
  public void LeaveItOutForSomeoneWatching()
  {
    FlagOn();

    var cut = Open(BotsGame(), playerId: null);

    cut.FindAll(Line).Should().BeEmpty();
  }

  [Fact]
  public void StartAFriendsTableUnderTheSameNameAndOpenItsLobby()
  {
    FlagOn();
    ScriptTheNewTable();
    var cut = Open(BotsGame());
    Api.Game = Game(NewTable, Player(NewSeat, "Ana", 0));

    cut.Find(Line).Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be($"http://localhost/games/{NewTable}?playerId={NewSeat}"));
    var starts = Api.Requests.Where(r => r.Method == HttpMethod.Post && r.PathAndQuery != "/api/usage").Select(r => r.PathAndQuery);
    starts.Should().Equal("/api/games", $"/api/games/{NewTable}/players");
    using var join = JsonDocument.Parse(Api.Requests.Single(r => r.PathAndQuery == $"/api/games/{NewTable}/players").Body!);
    join.RootElement.GetProperty("name").GetString().Should().Be("Ana");
    join.RootElement.GetProperty("team").GetString().Should().Be("NorthSouth");
  }

  [Fact]
  public void RememberTheNewSeatSoTheLobbyOpensAsTheHost()
  {
    FlagOn();
    ScriptTheNewTable();
    var cut = Open(BotsGame());
    Api.Game = Game(NewTable, Player(NewSeat, "Ana", 0));

    cut.Find(Line).Click();

    cut.WaitForAssertion(() => JSInterop.Invocations["localStorage.setItem"]
      .Where(i => (string?)i.Arguments[0] == SeatMemory.StorageKey)
      .Select(i => JsonSerializer.Deserialize<RememberedSeat>((string)i.Arguments[1]!, JsonSerializerOptions.Web))
      .Should().Contain(new RememberedSeat(NewTable, NewSeat, "Ana", NewToken)));
  }

  [Fact]
  public void CountTheTapAsAUsageEvent()
  {
    FlagOn();
    ScriptTheNewTable();
    var cut = Open(BotsGame());
    Api.Game = Game(NewTable, Player(NewSeat, "Ana", 0));

    cut.Find(Line).Click();

    cut.WaitForAssertion(() => Api.Usage.Should().Contain(("FamilyInviteTapped", null)));
  }

  [Fact]
  public void AppendItsUsageEventAfterTheOthers()
  {
    var names = Enum.GetNames<Hoss.Features.Usage.UsageEvent>();
    Array.IndexOf(names, "FamilyInviteTapped").Should().Be(Array.IndexOf(names, "RatingAsked") + 1, "the wire carries the name; new ones go at the end");
  }

  [Fact]
  public void StayOnTheWonScreenAndSaySoWhenTheTablesAreFull()
  {
    FlagOn();
    Api.Reject(HttpMethod.Post, "/api/games", ProblemTitles.TablesFull, "The server's own sentence.");
    Api.Reply(HttpMethod.Post, "/api/usage", System.Net.HttpStatusCode.NoContent);
    var cut = Open(BotsGame());

    cut.Find(Line).Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=family-invite-error]").Should().NotBeNull());
    TextOf(cut.Find("[data-testid=family-invite-error]")).Should().Be(Session.ErrorIn(Words.English));
    Session.ErrorIn(Words.English).Should().NotBeNullOrWhiteSpace();
    Navigation.Uri.Should().EndWith($"/games/{Code}/play?playerId={Ana}");
    cut.Find("[data-testid=game-won]").Should().NotBeNull();
  }

  // The table was opened but the seat could not be taken: the page goes back to the finished game it shows.
  [Fact]
  public void KeepShowingTheFinishedGameWhenTheSeatCannotBeTaken()
  {
    FlagOn();
    Api.Reply(HttpMethod.Post, "/api/games", new CreateGameResponse(NewTable));
    Api.Reject(HttpMethod.Post, $"/api/games/{NewTable}/players", ProblemTitles.TablesFull, "The server's own sentence.");
    Api.Reply(HttpMethod.Post, "/api/usage", System.Net.HttpStatusCode.NoContent);
    var cut = Open(BotsGame());

    cut.Find(Line).Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=family-invite-error]").Should().NotBeNull());
    Session.GameId.Should().Be(Code);
    cut.Find("[data-testid=game-won]").Should().NotBeNull();
    Navigation.Uri.Should().EndWith($"/games/{Code}/play?playerId={Ana}");
  }
}
