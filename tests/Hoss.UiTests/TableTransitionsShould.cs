using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The table's transitions, as the classes and attributes that start them: the page compares the table on
/// screen with the one the push brought and marks what changed. CSS does the moving (and stands still under
/// reduced motion, see <see cref="MotionStylesShould"/>).
/// </summary>
public sealed class TableTransitionsShould : UiTest
{
  private const int Ana = 1;
  private const int Ben = 2;

  private IRenderedComponent<Game> Open(GameResponse game, int playerId = Ana, string shown = "[data-testid=status]")
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find(shown));
    return cut;
  }

  private async Task PushAsync(IRenderedComponent<Game> cut, GameResponse next)
  {
    Api.Game = next;
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
  }

  [Fact]
  public void StandStillWhenATableIsFirstShown()
  {
    var cut = Open(AnasBidToBeatThree());

    cut.FindAll("[data-motion]").Should().BeEmpty();
    cut.FindAll("[data-enter]").Should().BeEmpty();
    cut.FindAll("[data-arrive-from], [data-collect-to], .arrived, .counting, [data-emphasis]").Should().BeEmpty();
  }

  [Fact]
  public async Task DealTheCardsFromTheDealerToEverySeatAndIntoYourHandOneByOne()
  {
    var cut = Open(Scored());

    await PushAsync(cut, Bidding(dealer: 3, current: 0) with { HandNumber = 10, Players = [.. Four.Select(p => p with { Cards = 6 })] });

    var mine = cut.FindAll("[data-testid=hand] .playing-card");
    mine.Select(c => c.GetAttribute("data-motion")).Should().AllBe("dealt").And.HaveCount(6);
    mine.Select(c => c.GetAttribute("style")).Should().Equal(Enumerable.Range(0, 6).Select(i => $"--motion-i: {i * 4}"),
      "Ana, left of the dealer, gets the first card of each round");
    cut.FindAll("[data-testid=card-backs-1] .playing-card").Select(c => c.GetAttribute("style"))
      .Should().Equal(Enumerable.Range(0, 6).Select(i => $"--motion-i: {i * 4 + 1}"));
    cut.Find("[data-testid=table-seat-left]").GetAttribute("style").Should().Be("--deal-x: 2; --deal-y: 0", "Dee deals from the right");
    cut.Find(".hand-row").GetAttribute("style").Should().Be("--deal-x: 1; --deal-y: -1");
  }

  [Fact]
  public async Task SlideTheNextStageOntoTheFeltAndTheActionsWithIt()
  {
    var bidding = Bidding(dealer: 3, current: 0, (0, Bid.Four), (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Pass));
    var cut = Open(bidding);

    await PushAsync(cut, bidding with { Stage = GameStage.SelectingTrump, WinningBid = new BidView(1, 0, Bid.Four) });

    var scene = cut.Find(".felt .scene");
    (scene.GetAttribute("data-scene"), scene.GetAttribute("data-enter")).Should().Be(("SelectingTrump", "true"));
    cut.Find(".actions").GetAttribute("data-enter").Should().Be("true");
  }

  [Fact]
  public async Task PlayEachNewBidOntoTheFeltFromItsSeat()
  {
    var cut = Open(Bidding(dealer: 0, current: 2, (1, Bid.Two)));

    await PushAsync(cut, AnasBidToBeatThree());

    cut.FindAll("[data-testid=bid-cards] [data-arrive-from]").Select(m => (m.GetAttribute("data-arrive-from"), m.QuerySelector(".value")!.TextContent))
      .Should().Equal(("top", "PASS"), ("right", "3"));
  }

  [Fact]
  public async Task GatherTheBidsToTheWinnerWhenBiddingEnds()
  {
    var bidding = Bidding(dealer: 3, current: 3, (0, Bid.Four), (1, Bid.Pass), (2, Bid.Pass));
    var cut = Open(bidding);

    await PushAsync(cut, Bidding(dealer: 3, current: 0, (0, Bid.Four), (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Pass)) with
    {
      Stage = GameStage.SelectingTrump,
      WinningBid = new BidView(1, 0, Bid.Four),
    });

    var gather = cut.Find("[data-testid=bid-collect]");
    gather.GetAttribute("data-collect-to").Should().Be("bottom", "Ana won the bid");
    gather.GetAttribute("aria-hidden").Should().Be("true");
    gather.QuerySelectorAll(".bid-card").Select(c => c.QuerySelector(".value")!.TextContent).Should().Equal("4", "PASS", "PASS", "PASS");
    gather.QuerySelector("[data-place=right] [data-arrive-from]")!.GetAttribute("data-arrive-from").Should().Be("right", "Dee's pass lands before it goes");
    cut.FindAll("[data-testid=bid-cards]").Should().BeEmpty();
    cut.FindAll("[data-testid=bid-next]").Should().BeEmpty();
  }

  [Fact]
  public async Task MoveTheTurnRingToTheNextSeat()
  {
    var cut = Open(Bidding(dealer: 0, current: 2, (1, Bid.Two)));

    await PushAsync(cut, Bidding(dealer: 0, current: 3, (1, Bid.Two), (2, Bid.Pass)));

    cut.Find("[data-testid=seat-badge-3]").ClassList.Should().Contain(["turn", "arrived"]);
    cut.Find("[data-testid=seat-badge-2]").ClassList.Should().NotContain("arrived");
  }

  [Fact]
  public async Task CueYouWhenTheTurnComesToYou()
  {
    var cut = Open(Bidding(dealer: 0, current: 3, (1, Bid.Two), (2, Bid.Pass)));

    await PushAsync(cut, AnasBidToBeatThree());

    cut.Find("[data-testid=my-badge]").ClassList.Should().Contain(["turn", "arrived"]);
  }

  [Fact]
  public async Task CountTheScoreUpInTheTopBarAndTheSidePanel()
  {
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, Scored(points: 5, northSouth: 23, eastWest: 24));

    var us = cut.Find("[data-testid=score-us] .count");
    us.ClassList.Should().Contain("counting").And.NotContain("big");
    us.GetAttribute("style").Should().Be("--count-from: 18; --count-to: 23");
    cut.Find("[data-testid=score-us]").TextContent.Should().Be("23");
    cut.Find("[data-testid=score-them] .count").ClassList.Should().NotContain("counting");
    cut.Find("[data-testid=panel-score] .points.us .count").ClassList.Should().Contain("counting");
  }

  [Fact]
  public async Task HoldTheScoresCountUntilTheLastTrickHasGoneToItsWinner()
  {
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, Scored(points: 5, northSouth: 23, eastWest: 24) with
    {
      LastTrick = new TrickView(1, [new(1, Card.Parse("QS")), new(2, Card.Parse("9S")), new(3, Card.Parse("AS")), new(0, Card.Parse("KS"))], WonBy: 3),
    });

    cut.Find("[data-testid=score-us] .count").ClassList.Should().Contain(["counting", "after-trick"]);
    cut.Find("[data-testid=panel-score] .points.us .count").ClassList.Should().Contain("after-trick");
    await cut.InvokeAsync(() => Clock.Advance(Hoss.Ui.Table.CardMotion.For(Hoss.Ui.Theme.HossThemes.Default.Palette).TakenTrick));
    await cut.InvokeAsync(() => Clock.Advance(Hoss.Ui.Pages.Game.HandDwell));
    cut.WaitForElement("[data-testid=hand-summary]");
    cut.Find("[data-testid=score-us] .count").ClassList.Should().Contain("after-trick", "the count keeps the timing it started with");
  }

  [Fact]
  public async Task CountAScoreAtOnceWhenNoTrickIsBeingCollected()
  {
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, Scored(points: 5, northSouth: 23, eastWest: 24));

    cut.Find("[data-testid=score-us] .count").ClassList.Should().Contain("counting").And.NotContain("after-trick");
  }

  [Fact]
  public async Task CountTheHandsChangeUpInTheSummary()
  {
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, Scored(points: 5, northSouth: 23, eastWest: 24));

    var us = cut.Find("[data-testid=summary-score-us] .count");
    us.ClassList.Should().Contain("counting");
    us.GetAttribute("style").Should().Be("--count-from: 18; --count-to: 23");
    cut.Find("[data-testid=summary-score-them] .count").ClassList.Should().NotContain("counting");
  }

  [Fact]
  public async Task GiveAHossSwingTheBigPop()
  {
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, Scored(bid: Bid.Hoss, taken: 6, points: 12, northSouth: 30, lone: 0));

    cut.Find("[data-testid=score-us] .count").ClassList.Should().Contain(["counting", "big"]);
    cut.Find("[data-testid=hand-summary]").ClassList.Should().Contain("big");
  }

  [Fact]
  public void GiveAnOrdinaryHandTheUsualSummary()
  {
    var cut = Open(Scored(points: 5));

    cut.Find("[data-testid=hand-summary]").ClassList.Should().NotContain("big");
  }

  [Fact]
  public async Task SlideTheDiscardAwayFaceDown()
  {
    var cut = Open(HossSwap(["AS", "KS", "QS", "JC", "9D", "10H"]));

    await PushAsync(cut, HossSwap(["AS", "KS", "QS", "JC", "10H"], new PartnerAsk(PartnerCardRequest.BestOf, Suit.Spades)));

    var ghost = cut.Find("[data-testid=discard-ghost] .playing-card");
    ghost.ClassList.Should().Contain("back");
    ghost.GetAttribute("data-motion").Should().Be("discarded");
  }

  [Fact]
  public async Task LandThePartnersCardInYourHandTaggedFromThem()
  {
    var cut = Open(HossSwap(["AS", "KS", "QS", "JC", "10H"], new PartnerAsk(PartnerCardRequest.BestOf, Suit.Spades)));

    await PushAsync(cut, Received(["AS", "KS", "QS", "JS", "JC", "10H"], "JS"));

    var card = cut.Find("[data-testid=hand] [data-testid=card-JS]");
    card.GetAttribute("data-motion").Should().Be("received");
    card.QuerySelector("[data-testid=card-tag]")!.TextContent.Should().Be("FROM CY");
    cut.FindAll("[data-testid=hand] [data-motion=received]").Should().HaveCount(1);
  }

  [Fact]
  public async Task ShowTheOthersTheCardCrossingTheTable()
  {
    var cut = Open(HossSwap(["9C", "10C"], new PartnerAsk(PartnerCardRequest.BestOf, Suit.Spades)), Ben);

    await PushAsync(cut, Received(["9C", "10C"], received: null));

    var ghost = cut.Find("[data-testid=handover]");
    (ghost.GetAttribute("data-from"), ghost.GetAttribute("data-to")).Should().Be(("left", "right"));
    ghost.QuerySelector(".playing-card")!.GetAttribute("data-motion").Should().Be("handover");
  }

  [Fact]
  public void EnterTheHandSummaryTheInfoSheetAndTheWinWithTheirOwnMotion()
  {
    var cut = Open(Scored(points: 5));
    cut.Find("[data-testid=game-info]").Click();

    cut.Find(".modal-scrim").GetAttribute("data-enter").Should().Be("rise");
    cut.Find("[data-testid=game-info-sheet]").GetAttribute("data-enter").Should().Be("pull-down");
  }

  [Fact]
  public void BurstTheSparklesWhenWeWin()
  {
    var cut = Open(Won(), shown: "[data-testid=game-won]");

    cut.Find("[data-testid=game-won]").GetAttribute("data-enter").Should().Be("won");
    cut.Find("[data-testid=sparkles]").ClassList.Should().Contain("burst");
  }

  private static GameResponse Received(string[] hand, string? received) =>
    Playing(hand, current: 1, leader: 1, plays: [], trump: Suit.Spades) with
    {
      LoneSeat = 0, SittingOut = 2, LastTrick = null,
      ReceivedCard = received is null ? null : Card.Parse(received),
      Bids = [new(1, 0, Bid.Hoss)], WinningBid = new BidView(1, 0, Bid.Hoss),
    };
}
