using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Features.PlaceBid;
using Hoss.Ui.Pages;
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
  public void ShowTheHighBidAndWhoHoldsIt()
  {
    var cut = Open(AnasBidToBeatThree());

    TextOf(cut.Find("[data-testid=high-bid]")).Should().Be("HIGH BID 3 · DEE");
  }

  [Fact]
  public void SayNobodyHasBidYet()
  {
    var cut = Open(Bidding(dealer: 3, current: 0));

    TextOf(cut.Find("[data-testid=bidding]")).Should().Contain("NO BIDS YET");
    cut.FindAll("[data-testid=high-bid]").Should().BeEmpty();
  }

  [Fact]
  public void ChipEachSeatsBidNextToItsSeat()
  {
    var cut = Open(AnasBidToBeatThree());

    TextOf(cut.Find("[data-testid=table-seat-left] [data-testid=bid-chip-left]")).Should().Be("2");
    TextOf(cut.Find("[data-testid=table-seat-top] [data-testid=bid-chip-top]")).Should().Be("PASS");
    TextOf(cut.Find("[data-testid=table-seat-right] [data-testid=bid-chip-right]")).Should().Be("3");
    cut.FindAll("[data-testid=bid-chip-bottom]").Should().BeEmpty("Ana has not bid yet");
    cut.Find("[data-testid=status]").TextContent.Should().Be("YOUR BID · BEAT 3");
  }

  [Fact]
  public void GreyOutAPassAndMarkTheHighBid()
  {
    var cut = Open(AnasBidToBeatThree());

    cut.Find("[data-testid=bid-chip-top]").ClassList.Should().Contain("passed");
    cut.Find("[data-testid=bid-chip-right]").ClassList.Should().Contain("high").And.NotContain("passed");
    cut.Find("[data-testid=bid-chip-left]").ClassList.Should().NotContain("high");
  }

  [Fact]
  public void ChipYourOwnBidOnTheFeltByYourSeat()
  {
    var cut = Open(Bidding(dealer: 3, current: 1, (0, Bid.Hoss)));

    var mine = cut.Find("[data-testid=table] [data-testid=bid-chip-bottom]");
    mine.QuerySelector(".bid")!.TextContent.Should().Be("HOSS");
    TextOf(mine).Should().Be("YOU HOSS");
  }

  [Fact]
  public void LeaveTheBidsOffTheSeatBadges()
  {
    var cut = Open(AnasBidToBeatThree());

    cut.FindAll("[data-testid^=seat-badge-] [data-testid^=bid-chip-]").Should().BeEmpty();
  }

  [Fact]
  public void OfferOnlyTheBidsThatAreLegalNow()
  {
    var cut = Open(AnasBidToBeatThree());

    Enabled(cut).Should().Equal("bid-Pass", "bid-Four", "bid-Five", "bid-Six", "bid-Hoss");
    cut.FindAll("[data-testid=bid-pad] button[disabled]").Select(b => b.GetAttribute("data-testid"))
      .Should().Equal("bid-One", "bid-Two", "bid-Three");
    cut.FindAll("[data-testid=bid-DoubleHoss]").Should().BeEmpty("only the dealer may overcall, and only a Hoss");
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
    cut.Find("[data-testid=status]").TextContent.Should().Be("DEE IS BIDDING");
    cut.Find("[data-testid=seat-badge-3]").ClassList.Should().Contain("turn");
  }

  [Fact]
  public void StickTheDealerWhenEveryonePassed()
  {
    var cut = Open(Bidding(dealer: 0, current: 0, (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Pass)));

    cut.Find("[data-testid=bid-Pass]").HasAttribute("disabled").Should().BeTrue();
    cut.Find("[data-testid=bid-note]").TextContent.Should().Be("Everyone passed. You must bid.");
  }

  [Fact]
  public void OfferTheDealerTheDoubleHossOverTheOtherTeamsHoss()
  {
    var cut = Open(Bidding(dealer: 0, current: 0, (1, Bid.Hoss)));
    Api.Reply(HttpMethod.Post, BidPath, new PlaceBidResponse(Code, Ana, Bid.DoubleHoss, GameStage.SelectingTrump, 0, Ana, Bid.DoubleHoss));

    TextOf(cut.Find("[data-testid=bidding]")).Should().Contain("BEN WENT HOSS!");
    cut.Find("[data-testid=bid-note]").TextContent.Should().Be("Only you, the dealer, can still bid.");
    Enabled(cut).Should().Equal("bid-Pass", "bid-DoubleHoss");

    cut.Find("[data-testid=bid-DoubleHoss]").Click();

    cut.WaitForAssertion(() => Api.BodyOf<BidRequest>(HttpMethod.Post, BidPath).Should().Be(new BidRequest(Bid.DoubleHoss)));
  }

  [Fact]
  public void ShowARefusedBidInTheStatusLine()
  {
    var cut = Open(AnasBidToBeatThree());
    Api.Reject(HttpMethod.Post, BidPath, nameof(BidTooLow));

    cut.Find("[data-testid=bid-Five]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").TextContent.Should().Be("Bid higher than the high bid."));
  }
}
