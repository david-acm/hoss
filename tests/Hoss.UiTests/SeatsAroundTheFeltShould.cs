using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The table as a table at every width (the CSS places it; phones too): your partner across the top of the felt,
/// the opponents on its left and right, you at the bottom; the felt's edges in the team colours (yours along the
/// top and bottom, theirs along the sides); and each seat's bid in a chip by that seat from the first bid into the
/// first trick, after which only the bid winner keeps a small "bid 4".
/// </summary>
public sealed class SeatsAroundTheFeltShould : UiTest
{
  private IRenderedComponent<Game> Open(GameResponse game, int playerId = 1)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be(game.Stage.ToString()));
    return cut;
  }

  /// <summary>Ana (1) and Cy (3) are partners, as are Ben (2) and Dee (4); each viewer sees their partner across.</summary>
  [Theory]
  [InlineData(1, "Cy", "Ben", "Dee")]
  [InlineData(2, "Dee", "Cy", "Ana")]
  [InlineData(3, "Ana", "Dee", "Ben")]
  [InlineData(4, "Ben", "Ana", "Cy")]
  public void SeatYourPartnerAcrossTheTopAndTheOpponentsOnTheSides(int viewer, string partner, string left, string right)
  {
    var cut = Open(AnasBidToBeatThree(), viewer);

    var top = cut.Find("[data-testid=table-seat-top] [data-testid^=seat-badge-]");
    TextOf(top).Should().StartWith(partner);
    top.QuerySelector(".team-marker")!.ClassList.Should().Contain("us", "your partner is on your team");
    foreach (var (place, name) in new[] { ("left", left), ("right", right) })
    {
      var badge = cut.Find($"[data-testid=table-seat-{place}] [data-testid^=seat-badge-]");
      TextOf(badge).Should().StartWith(name);
      badge.QuerySelector(".team-marker")!.ClassList.Should().Contain("them", $"{name} on the {place} is an opponent");
    }
  }

  [Fact]
  public void EdgeTheFeltInYourTeamsColourTopAndBottomAndTheirsOnTheSides()
  {
    var cut = Open(AnasBidToBeatThree());

    var edges = cut.FindAll("[data-testid=table] [data-testid^=felt-edge-]")
      .ToDictionary(e => e.GetAttribute("data-testid")!["felt-edge-".Length..], e => e.ClassList.Contains("us") ? "us" : "them");
    edges.Should().BeEquivalentTo(new Dictionary<string, string> { ["top"] = "us", ["bottom"] = "us", ["left"] = "them", ["right"] = "them" });
    cut.Find("[data-testid=felt-edge-top]").GetAttribute("aria-hidden").Should().Be("true", "the badges already say who is on which team");
  }

  [Theory]
  [InlineData(GameStage.SelectingTrump)]
  [InlineData(GameStage.Exchanging)]
  public void KeepTheBidChipsWhileTrumpIsNamedAndTheHossSwapRuns(GameStage stage)
  {
    var game = Bidding(dealer: 0, current: 3, (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Hoss), (0, Bid.Pass)) with
    {
      Stage = stage,
      WinningBid = new BidView(4, 3, Bid.Hoss),
      Trump = stage == GameStage.Exchanging ? Suit.Spades : null,
      LoneSeat = 3,
      SittingOut = 1,
    };

    var cut = Open(game);

    cut.FindAll("[data-testid^=bid-chip-]").Select(c => (c.GetAttribute("data-testid"), c.QuerySelector(".bid")!.TextContent))
      .Should().Equal(("bid-chip-left", "PASS"), ("bid-chip-top", "PASS"), ("bid-chip-right", "HOSS"), ("bid-chip-bottom", "PASS"));
    cut.Find("[data-testid=bid-chip-right]").ClassList.Should().Contain("high");
    cut.FindAll("[data-testid=won-bid]").Should().BeEmpty();
  }

  [Fact]
  public void KeepTheBidChipsThroughTheFirstTrick()
  {
    var cut = Open(Playing(hand: ["KS"], current: 0, leader: 1, plays: [(1, "QS")]) with { TricksTaken = new(0, 0), LastTrick = null });

    cut.FindAll("[data-testid^=bid-chip-]").Select(c => c.QuerySelector(".bid")!.TextContent).Should().Equal("2", "PASS", "3", "4");
    cut.Find("[data-testid=bid-chip-bottom]").ClassList.Should().Contain("high", "Ana won the bid with her 4");
  }

  [Fact]
  public void ShrinkTheBidsToTheWinnersSmallTagAfterTheFirstTrick()
  {
    var cut = Open(Playing(hand: ["KS"], current: 0, leader: 1, plays: [(1, "QS")]) with { WinningBid = new BidView(4, 3, Bid.Four) });

    cut.FindAll("[data-testid^=bid-chip-]").Should().BeEmpty();
    TextOf(cut.Find("[data-testid=table-seat-right] [data-testid=seat-badge-3] [data-testid=won-bid]")).Should().Be("bid 4");
    cut.FindAll("[data-testid=won-bid]").Should().HaveCount(1);
  }

  [Fact]
  public void TagYourOwnWinningBidByYourSeatOnTheFelt()
  {
    var cut = Open(Playing(hand: ["KS"], current: 0, leader: 1, plays: [(1, "QS")]));

    TextOf(cut.Find("[data-testid=table] [data-testid=won-bid]")).Should().Be("YOU bid 4");
    cut.FindAll("[data-testid^=seat-badge-] [data-testid=won-bid]").Should().BeEmpty();
  }

  [Fact]
  public void KeepTheTurnRingAndTheSittingOutStateOnTheSeatsAroundTheFelt()
  {
    var game = Playing(hand: ["KS"], current: 3, leader: 1, plays: [(1, "QS")]) with { LoneSeat = 1, SittingOut = 3 };

    var cut = Open(game, playerId: 1);

    cut.Find("[data-testid=table-seat-right] [data-testid=seat-badge-3]").ClassList.Should().Contain(["turn", "out"]);
    TextOf(cut.Find("[data-testid=seat-badge-3]")).Should().EndWith("OUT");
  }
}
