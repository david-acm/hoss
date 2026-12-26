using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Features.PlaceBid;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>The bidding screen: what the table shows while bids go round, and the bids it lets you make.</summary>
public sealed class BiddingShould : UiTest
{
  private const int Ana = 1;

  private static string BidPath => $"/api/games/{Code}/players/{Ana}/bids";

  private IRenderedComponent<Game> Open(GameResponse game)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=bidding]"));
    return cut;
  }

  private static IEnumerable<string> Enabled(IRenderedComponent<Game> cut) =>
    cut.FindAll("[data-testid=bid-pad] button:not([disabled])").Select(b => b.GetAttribute("data-testid")!);

  [Fact]
  public void LayEachSeatsBidAsACardInItsSpotOnTheFelt()
  {
    var cut = Open(AnasBidToBeatThree());

    cut.FindAll("[data-testid=table] [data-testid=bid-cards] [data-place]")
      .Select(s => (s.GetAttribute("data-place"), s.QuerySelector(".value")?.TextContent, s.QuerySelector(".label")?.TextContent))
      .Should().Equal(("left", "2", "BEN"), ("top", "PASS", "CY"), ("right", "3", "DEE"), ("bottom", null, null));
    cut.Find("[data-testid=bid-left] .bid-card .caption").TextContent.Should().Be("BID");
    cut.Find("[data-testid=status]").TextContent.Should().Be("YOUR BID");
  }

  [Fact]
  public void DimAPassAndCrownTheHighBidInItsTeamsColour()
  {
    var cut = Open(AnasBidToBeatThree());

    cut.Find("[data-testid=bid-top] .bid-card").ClassList.Should().Contain("passed").And.NotContain("high");
    var high = cut.Find("[data-testid=bid-right] .bid-card");
    high.ClassList.Should().Contain(["high", "them"]).And.NotContain("passed");
    TextOf(high.QuerySelector("[data-testid=high-bid-tag]")!).Should().Be("HIGH BID");
    high.QuerySelector("[data-testid=high-bid-tag] [data-testid=crown]").Should().NotBeNull();
    cut.FindAll("[data-testid=high-bid-tag]").Should().HaveCount(1);
    cut.Find("[data-testid=bid-left] .bid-card").ClassList.Should().NotContain("high");
  }

  [Fact]
  public void LeaveAnEmptySpotForYourBid()
  {
    var cut = Open(AnasBidToBeatThree());

    var mine = cut.Find("[data-testid=bid-bottom] [data-testid=bid-next]");
    TextOf(mine).Should().Be("YOUR BID");
    cut.FindAll("[data-testid=bid-bottom] .bid-card").Should().BeEmpty();
  }

  [Fact]
  public void NameWhoBidsNextInTheirEmptySpot()
  {
    var cut = Open(AnasBidToBeatThree() with { CurrentSeat = 3, Bids = [new(2, 1, Bid.Two), new(3, 2, Bid.Pass)] });

    TextOf(cut.Find("[data-testid=bid-right] [data-testid=bid-next]")).Should().Be("DEE BIDS NEXT");
    cut.FindAll("[data-testid=bid-bottom]").Should().BeEmpty("Ana bids after Dee");
  }

  [Theory]
  [InlineData(Bid.Hoss, new[] { "HOSS" })]
  [InlineData(Bid.DoubleHoss, new[] { "DOUBLE", "HOSS" })]
  public void WriteAHossOnItsCardAWordALine(Bid bid, string[] lines)
  {
    var cut = Open(Bidding(dealer: 0, current: 0, (1, bid)));

    var card = cut.Find("[data-testid=bid-left] .bid-card");
    card.ClassList.Should().Contain("words");
    card.QuerySelectorAll(".value .word").Select(w => w.TextContent).Should().Equal(lines);
    card.GetAttribute("aria-label").Should().Be($"Ben bid {TableView.BidText(bid)}, the high bid");
  }

  [Fact]
  public void LeaveTheMiddleOfTheFeltToTheBidCards()
  {
    var cut = Open(AnasBidToBeatThree());

    cut.FindAll("[data-testid=high-bid]").Should().BeEmpty("the crown on the bid card says it");
    TextOf(cut.Find("[data-testid=bidding]")).Should().Be("BEN → CY → DEE → YOU");
  }

  [Fact]
  public void LeaveTheBidsOffTheSeatBadges()
  {
    var cut = Open(AnasBidToBeatThree());

    cut.FindAll("[data-testid^=seat-badge-] [data-testid^=bid-]").Should().BeEmpty();
    cut.FindAll("[data-testid=won-bid]").Should().BeEmpty();
  }

  [Fact]
  public void OfferOnlyTheBidsThatAreLegalNow()
  {
    var cut = Open(AnasBidToBeatThree());

    Enabled(cut).Should().Equal("bid-Pass", "bid-Four", "bid-Five", "bid-Six", "bid-Hoss");
    cut.FindAll("[data-testid=bid-pad] button[disabled]").Select(b => b.GetAttribute("data-testid"))
      .Should().Equal("bid-One", "bid-Two", "bid-Three");
    cut.FindAll("[data-testid=bid-DoubleHoss]").Should().BeEmpty("only a Hoss can be overcalled");
  }

  [Fact]
  public void PlaceTheBidThatWasTapped()
  {
    var cut = Open(AnasBidToBeatThree());
    Api.Reply(HttpMethod.Post, BidPath, new PlaceBidResponse(Code, Ana, Bid.Four, GameStage.SelectingTrump, 0, Ana, Bid.Four));

    cut.Find("[data-testid=bid-Four]").Click();

    cut.WaitForAssertion(() => Api.BodyOf<BidRequest>(HttpMethod.Post, BidPath).Should().Be(new BidRequest(Bid.Four)));
  }

  [Fact]
  public void ShowWhoWeAreWaitingOnAndOfferNoBids()
  {
    var cut = Open(AnasBidToBeatThree() with { CurrentSeat = 3, Bids = [new(2, 1, Bid.Two), new(3, 2, Bid.Pass)] });

    cut.FindAll("[data-testid=bid-pad]").Should().BeEmpty();
    cut.Find("[data-testid=status]").TextContent.Should().Be("Waiting for Dee to bid");
    cut.Find("[data-testid=seat-badge-3]").ClassList.Should().Contain("turn");
  }

  [Fact]
  public void StickTheDealerWhenEveryonePassed()
  {
    var cut = Open(Bidding(dealer: 0, current: 0, (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Pass)));

    cut.Find("[data-testid=bid-Pass]").HasAttribute("disabled").Should().BeTrue();
    cut.Find("[data-testid=status-detail]").TextContent.Should().Be("Everyone passed. You must bid.");
    cut.FindAll("[data-testid=bid-note]").Should().BeEmpty("the felt is the bid cards'; the line above the hand says what to do");
  }

  [Fact]
  public void OfferTheDealerTheDoubleHossOverTheOtherTeamsHoss()
  {
    var cut = Open(Bidding(dealer: 0, current: 0, (1, Bid.Hoss)));
    Api.Reply(HttpMethod.Post, BidPath, new PlaceBidResponse(Code, Ana, Bid.DoubleHoss, GameStage.SelectingTrump, 0, Ana, Bid.DoubleHoss));

    cut.Find("[data-testid=bid-left] .bid-card").ClassList.Should().Contain("high", "Ben's Hoss stands");
    cut.Find("[data-testid=status-detail]").TextContent.Should().Be("Overcall or pass");
    cut.FindAll("[data-testid=bid-note]").Should().BeEmpty();
    Enabled(cut).Should().Equal("bid-Pass", "bid-DoubleHoss");

    cut.Find("[data-testid=bid-DoubleHoss]").Click();

    cut.WaitForAssertion(() => Api.BodyOf<BidRequest>(HttpMethod.Post, BidPath).Should().Be(new BidRequest(Bid.DoubleHoss)));
  }

  /// <summary>Ana deals nothing and bid Three before Dee's Hoss: she is asked again, her Three making room for her answer.</summary>
  [Fact]
  public void OfferAnOpponentWhoAlreadyBidTheDoubleHoss()
  {
    var cut = Open(Bidding(dealer: 3, current: 0, (0, Bid.Three), (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Hoss)));

    cut.Find("[data-testid=status]").TextContent.Should().Be("YOUR BID");
    cut.Find("[data-testid=status-detail]").TextContent.Should().Be("Overcall or pass");
    cut.Find("[data-testid=bid-next]").TextContent.Should().Contain("YOUR BID");
    cut.Find("[data-testid=bid-right] .bid-card").ClassList.Should().Contain("high", "Dee's Hoss stands");
    Enabled(cut).Should().Equal("bid-Pass", "bid-DoubleHoss");
  }

  [Fact]
  public void LeaveAnEmptySpotForEveryoneAskedAboutAHoss()
  {
    var cut = Open(EveryoneAskedAboutDeesHoss(current: 0));

    TextOf(cut.Find("[data-testid=bid-bottom] [data-testid=bid-next]")).Should().Be("YOUR BID");
    TextOf(cut.Find("[data-testid=bid-top] [data-testid=bid-next]")).Should().Be("CY BIDS NEXT");
    TextOf(cut.Find("[data-testid=bid-left] [data-testid=bid-next]")).Should().Be("BEN BIDS NEXT");
    Enabled(cut).Should().Equal("bid-Pass", "bid-DoubleHoss");
  }

  /// <summary>As long as the server says it waits, so a change of the setting needs no new app.</summary>
  [Theory]
  [InlineData(1, "1 second to answer")]
  [InlineData(3, "3 seconds to answer")]
  [InlineData(8, "8 seconds to answer")]
  public void RunABarOutWithTheTimeToAnswerAHoss(int seconds, string label)
  {
    var cut = Open(EveryoneAskedAboutDeesHoss(current: 0) with { AnswerSeconds = seconds });

    var bar = cut.Find("[data-testid=bid-pad] [data-testid=answer-time]");
    bar.GetAttribute("style").Should().Be($"--time-left: {seconds}s; --seconds: {seconds}");
    bar.GetAttribute("aria-label").Should().Be(label);
  }

  [Fact]
  public void ShowNoBarWhenThereIsNoTimeLimit()
  {
    var cut = Open(EveryoneAskedAboutDeesHoss(current: 0) with { AnswerSeconds = null });

    cut.Find("[data-testid=bid-DoubleHoss]");
    cut.FindAll("[data-testid=answer-time]").Should().BeEmpty();
  }

  [Fact]
  public void SetNoTimeLimitOnAnOrdinaryBid() =>
    Open(AnasBidToBeatThree()).FindAll("[data-testid=answer-time]").Should().BeEmpty();

  [Fact]
  public void ShowARefusedBidInTheStatusLine()
  {
    var cut = Open(AnasBidToBeatThree());
    Api.Reject(HttpMethod.Post, BidPath, nameof(BidTooLow));

    cut.Find("[data-testid=bid-Five]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").TextContent.Should().Be("Bid higher than the high bid."));
  }
}
