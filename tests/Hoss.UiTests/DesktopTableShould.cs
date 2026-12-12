using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The markup the desktop layout places (the CSS decides the viewport): each other seat in its own spot
/// with its card backs, and the side panel. On a phone the backs and the panel are hidden by CSS.
/// </summary>
public sealed class DesktopTableShould : UiTest
{
  private IRenderedComponent<Game> Open(GameResponse game, int playerId = 1)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be(game.Stage.ToString()));
    return cut;
  }

  [Fact]
  public void PutEachOtherSeatInItsOwnSpotAroundTheTable()
  {
    var cut = Open(AnasTurnToFollowSpades());

    cut.Find("[data-testid=table-seat-left] [data-testid=seat-badge-1]").TextContent.Should().Contain("Ben");
    cut.Find("[data-testid=table-seat-top] [data-testid=seat-badge-2]").TextContent.Should().Contain("Cy");
    cut.Find("[data-testid=table-seat-right] [data-testid=seat-badge-3]").TextContent.Should().Contain("Dee");
  }

  [Fact]
  public void FanEachOtherSeatsCardBacksByHowManyTheyHold()
  {
    var game = AnasTurnToFollowSpades() with
    {
      Players = [.. Four.Select(p => p with { Cards = p.Seat switch { 1 => 4, 2 => 5, _ => 3 } })],
    };

    var cut = Open(game);

    cut.FindAll("[data-testid=table-seat-left] [data-testid=card-backs-1] .back").Should().HaveCount(4);
    cut.FindAll("[data-testid=table-seat-top] [data-testid=card-backs-2] .back").Should().HaveCount(5);
    cut.FindAll("[data-testid=table-seat-right] [data-testid=card-backs-3] .back").Should().HaveCount(3);
    cut.Find("[data-testid=card-backs-1]").GetAttribute("aria-label").Should().Be("Ben holds 4 cards");
  }

  [Fact]
  public void KeepTheGameInfoInASidePanel()
  {
    var cut = Open(AnasTurnToFollowSpades());

    cut.Find("aside.side [data-testid=side-panel]").Should().NotBeNull();
    cut.Find("[data-testid=panel-dealer]").TextContent.Should().Be("Dee");
    cut.FindAll("[data-testid=game-info-sheet]").Should().BeEmpty("the sheet stays closed until the ⓘ is pressed");
  }

  [Fact]
  public void LeaveTheSidePanelOffTheGameWonScreen()
  {
    var cut = Open(Won());

    cut.FindAll("[data-testid=side-panel]").Should().BeEmpty();
  }
}
