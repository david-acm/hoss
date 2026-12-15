using Hoss.Domain;
using Hoss.Features.GetGame;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.GetGame;

/// <summary>Tonight's series, from the games before this one in its rematch chain.</summary>
public class GameViewSeriesShould
{
  private static HossGame WonBy(Team team) => Given([.. ReadyToDeal, new V1.GameWon(team)]);

  private static readonly HossGame NewLobby = Given(FullTable);

  [Fact]
  public void Have_no_series_for_a_game_that_is_not_a_rematch()
  {
    GameView.SeriesOf([], NewLobby).Should().BeNull();
    GameView.SeriesOf([], WonBy(Team.NorthSouth)).Should().BeNull();
  }

  [Fact]
  public void Number_the_game_and_count_each_teams_wins_before_it()
  {
    GameView.SeriesOf([WonBy(Team.NorthSouth), WonBy(Team.NorthSouth)], NewLobby).Should().Be(new SeriesView(3, 2, 0));
  }

  [Fact]
  public void Count_this_game_once_it_is_won()
  {
    GameView.SeriesOf([WonBy(Team.NorthSouth), WonBy(Team.EastWest)], WonBy(Team.EastWest)).Should().Be(new SeriesView(3, 1, 2));
  }

  [Fact]
  public void Put_the_series_on_the_view_as_given()
  {
    GameView.For(NewLobby, viewer: null, new SeriesView(2, 1, 0)).Series.Should().Be(new SeriesView(2, 1, 0));
    GameView.For(NewLobby, viewer: null).Series.Should().BeNull();
  }
}
