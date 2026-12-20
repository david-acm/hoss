using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Components;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Components;

/// <summary>The desktop side panel: the game info the phone keeps behind the ⓘ sheet, always in view.</summary>
public sealed class TableInfoShould : UiTest
{
  private IRenderedComponent<TableInfo> Panel(GameResponse? game = null, int viewer = 1) =>
    Render<TableInfo>(p => p.Add(s => s.View, TableView.For(game ?? AnasTurnToFollowSpades(), viewer)));

  [Fact]
  public void ShowTheScoreWithPartnersUsFirst()
  {
    var score = TextOf(Panel().Find("[data-testid=panel-score]"));

    score.Should().Contain("GAME SCORE · FIRST TO 31").And.Contain("US · Ana & Cy 18").And.Contain("THEM · Ben & Dee 24");
  }

  [Fact]
  public void ShowTheHandDealerTrumpAndTrick()
  {
    var cut = Panel();

    cut.Find("[data-testid=panel-hand]").TextContent.Should().Be("9");
    cut.Find("[data-testid=panel-dealer]").TextContent.Should().Be("Dee");
    cut.Find("[data-testid=panel-trump]").TextContent.Should().Be("Hearts");
    cut.Find("[data-testid=panel-trick]").TextContent.Should().Be("2 of 6");
  }

  [Fact]
  public void ListTheBidsInOrderMarkingTheHighOne()
  {
    var cut = Panel();

    cut.FindAll("[data-testid=panel-bids] li").Select(TextOf).Should().Equal("Ben 2", "Cy pass", "Dee 3", "You 4 ★");
    cut.Find("[data-testid=panel-bids] li.high").TextContent.Should().Contain("You");
    cut.Find("[data-testid=panel-need]").TextContent.Should().Be("You and Cy need 4 tricks.");
  }

  [Fact]
  public void LeaveTheBidsOutBeforeAnyoneBids()
  {
    Panel(Dealt(GameStage.Bidding, current: 0)).FindAll("[data-testid=panel-bids]").Should().BeEmpty();
  }

  [Fact]
  public void CountTheTricksThisHand()
  {
    TextOf(Panel().Find("[data-testid=panel-tricks]")).Should().Contain("US 0").And.Contain("THEM 1").And.Contain("NEED 4");
  }

  [Fact]
  public void LayTheLastTrickOutAroundTheTableWithWhoTookIt()
  {
    var last = Panel().Find("[data-testid=panel-last-trick]");

    last.QuerySelector("[data-testid=trick-left] [data-testid=card-AC]").Should().NotBeNull("Ben sits on Ana's left");
    last.QuerySelector("[data-testid=trick-bottom] [data-testid=card-9C]").Should().NotBeNull();
    last.QuerySelector("[data-testid=card-AC]")!.ClassList.Should().Contain("winning");
    last.QuerySelector("[data-testid=panel-last-winner]")!.TextContent.Should().Be("Ben won with A♣︎");
  }

  [Fact]
  public void SayThereIsNoLastTrickYet()
  {
    var cut = Panel(Dealt(GameStage.Bidding, current: 0));

    cut.Find("[data-testid=panel-last-trick]").TextContent.Should().Contain("None yet");
    cut.FindAll("[data-testid=panel-last-trick] [data-testid^=card-]").Should().BeEmpty();
  }
}
