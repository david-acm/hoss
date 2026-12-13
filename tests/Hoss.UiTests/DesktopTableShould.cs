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
  public void ShowTheHossSignInTheTopBar()
  {
    var cut = Open(AnasTurnToFollowSpades());

    var sign = cut.Find(".top [data-testid=top-logo]");
    sign.TextContent.Trim().Should().Be("HOSS");
    sign.GetAttribute("aria-hidden").Should().Be("true");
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

  [Theory]
  [InlineData(1, "bottom", "left", "top", "right")]
  [InlineData(2, "right", "bottom", "left", "top")]
  [InlineData(3, "top", "right", "bottom", "left")]
  [InlineData(4, "left", "top", "right", "bottom")]
  public void PlaceEachCardOfTheTrickTowardItsPlayersSeatForTheViewer(int viewer, string ana, string ben, string cy, string dee)
  {
    var game = Playing(hand: ["KS"], current: 0, leader: 1, plays: [(1, "QS"), (2, "9S"), (3, "AS")]);

    var cut = Open(game, viewer);

    var trick = cut.Find("[data-testid=table] [data-testid=trick-area]");
    trick.QuerySelector($"[data-place={ben}] [data-testid=card-QS]").Should().NotBeNull($"Ben's card sits {ben} for player {viewer}");
    trick.QuerySelector($"[data-place={cy}] [data-testid=card-9S]").Should().NotBeNull($"Cy's card sits {cy} for player {viewer}");
    trick.QuerySelector($"[data-place={dee}] [data-testid=card-AS]").Should().NotBeNull($"Dee's card sits {dee} for player {viewer}");
    trick.QuerySelectorAll($"[data-place={ana}]").Should().HaveCount(viewer == 1 ? 1 : 0, "only Ana, on her turn, sees her empty spot");
  }

  [Fact]
  public void KeepTheHighTagAndLabelsOnThePlacedCards()
  {
    var cut = Open(AnasTurnToFollowSpades());

    cut.Find("[data-testid=table] [data-place=left]").TextContent.Should().Contain("BEN · LED");
    cut.Find("[data-testid=table] [data-place=right] [data-testid=card-tag]").TextContent.Should().Be("WINNING");
    cut.Find("[data-testid=table] [data-place=bottom]").TextContent.Should().Contain("YOURCARD");
  }

  [Fact]
  public void ShowNoSpotForTheSeatSittingOutAHoss()
  {
    var game = Playing(hand: ["KS"], current: 0, leader: 1, plays: [(1, "QS"), (3, "AS")]) with
    {
      LoneSeat = 0,
      SittingOut = 2,
      Players = [.. Four.Select(p => p with { Cards = p.Seat == 2 ? 0 : 5 })],
    };

    var cut = Open(game);

    cut.FindAll("[data-testid=table] [data-testid=trick-area] [data-place]").Select(s => s.GetAttribute("data-place"))
      .Should().BeEquivalentTo(["left", "right", "bottom"]);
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
