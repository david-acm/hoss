using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>Tonight's series (flag Series): the lobby and the game-won screen of a rematch say which game it is and how it stands.</summary>
public sealed class SeriesShould : UiTest
{
  private const int Ana = 1, Ben = 2;

  private static readonly SeriesView GameThree = new(3, NorthSouth: 2, EastWest: 1);

  private void SeriesOn() => Flags.Set(new Dictionary<string, bool> { [HossFeatures.Series] = true });

  private IRenderedComponent<Game> OpenWon(GameResponse game, int playerId = Ana)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game-won]").Should().NotBeNull());
    return cut;
  }

  private IRenderedComponent<Lobby> OpenLobby(GameResponse game, int? playerId = null)
  {
    Api.Game = game;
    Navigation.NavigateTo(playerId is { } id ? $"/games/{Code}?playerId={id}" : $"/games/{Code}");
    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=team-NorthSouth]").Should().NotBeNull());
    return cut;
  }

  [Fact]
  public void ShowTheSeriesFromOurSideAndNameTheNextGameOnTheGameWonScreen()
  {
    SeriesOn();

    var cut = OpenWon(Won() with { Series = GameThree });

    cut.Find("[data-testid=won-series]").TextContent.Should().Be("GAME 3 · US 2 – THEM 1");
    cut.Find("[data-testid=play-again]").TextContent.Should().Be("PLAY GAME 4");
  }

  [Fact]
  public void ShowTheOtherTeamTheSameSeriesFromTheirSide()
  {
    SeriesOn();

    var cut = OpenWon(Won() with { Series = GameThree }, Ben);

    cut.Find("[data-testid=won-series]").TextContent.Should().Be("GAME 3 · US 1 – THEM 2");
  }

  [Fact]
  public void KeepJoinRematchOnceSomeoneStartedIt()
  {
    SeriesOn();

    var cut = OpenWon(Won() with { Series = GameThree, RematchGameId = 5150 });

    cut.Find("[data-testid=play-again]").TextContent.Should().Be("JOIN REMATCH");
  }

  [Fact]
  public void LookAsTodayWithTheFlagOff()
  {
    var cut = OpenWon(Won() with { Series = GameThree });

    cut.FindAll("[data-testid=won-series]").Should().BeEmpty();
    cut.Find("[data-testid=play-again]").TextContent.Should().Be("PLAY AGAIN");
  }

  [Fact]
  public void LookAsTodayForTheFirstGameOfTheNight()
  {
    SeriesOn();

    var cut = OpenWon(Won());

    cut.FindAll("[data-testid=won-series]").Should().BeEmpty();
    cut.Find("[data-testid=play-again]").TextContent.Should().Be("PLAY AGAIN");
  }

  [Fact]
  public void AppearWhenTheFlagIsSwitchedOnWhileTheScreenIsOpen()
  {
    var cut = OpenWon(Won() with { Series = GameThree });

    SeriesOn();

    cut.WaitForAssertion(() => cut.Find("[data-testid=won-series]").TextContent.Should().Be("GAME 3 · US 2 – THEM 1"));
  }

  [Fact]
  public void ShowTheSeriesInTheLobbyOfARematch()
  {
    SeriesOn();

    var cut = OpenLobby(Game(Code, Player(1, "Ana", 0), Player(2, "Ben", 1)) with { Series = new SeriesView(2, 0, 1) }, playerId: Ana);

    cut.WaitForAssertion(() => cut.Find("[data-testid=lobby-series]").TextContent.Should().Be("GAME 2 · US 0 – THEM 1"));
  }

  [Fact]
  public void AppearInTheLobbyWhenTheFlagIsSwitchedOn()
  {
    var cut = OpenLobby(Game(Code, Player(1, "Ana", 0)) with { Series = new SeriesView(2, 1, 0) });

    SeriesOn();

    cut.WaitForAssertion(() => cut.Find("[data-testid=lobby-series]").TextContent.Should().Be("GAME 2 · US 1 – THEM 0"));
  }

  [Fact]
  public void ShowNoSeriesInTheLobbyWithTheFlagOff()
  {
    var cut = OpenLobby(Game(Code, Player(1, "Ana", 0)) with { Series = new SeriesView(2, 0, 1) });

    cut.FindAll("[data-testid=lobby-series]").Should().BeEmpty();
  }
}
