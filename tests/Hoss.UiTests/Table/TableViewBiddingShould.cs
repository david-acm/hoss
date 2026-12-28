using Hoss.Domain;
using Hoss.UiTests.Harness;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.BiddingTables;

namespace Hoss.UiTests.Table;

public sealed class TableViewBiddingShould
{
  private const int Ana = 1, Ben = 2, Cy = 3, Dee = 4;

  [Fact]
  public void OfferOnlyTheBidsThatBeatTheHighest()
  {
    var view = TableView.For(AnasBidToBeatThree(), Ana);

    view.IsMyBid.Should().BeTrue();
    view.LegalBids.Should().Equal(Bid.Pass, Bid.Four, Bid.Five, Bid.Six, Bid.Hoss);
  }

  [Fact]
  public void OfferNoBidsWhenItIsSomeoneElsesTurn()
  {
    var view = TableView.For(AnasBidToBeatThree(), Ben);

    view.IsMyBid.Should().BeFalse();
    view.LegalBids.Should().BeEmpty();
  }

  [Fact]
  public void NameTheHighBid() =>
    TableView.For(AnasBidToBeatThree(), Ana).HighBid.Should().Be(new Hoss.Features.GetGame.BidView(4, 3, Bid.Three));

  [Fact]
  public void HaveNoHighBidWhileEveryonePasses() =>
    TableView.For(Bidding(dealer: 0, current: 3, (1, Bid.Pass), (2, Bid.Pass)), Ana).HighBid.Should().BeNull();

  [Fact]
  public void LayEachSeatsLatestBidInItsSpotAndLeaveTheNextBiddersSpotEmpty() =>
    TableView.For(AnasBidToBeatThree(), Ana).BidSlots.Should().Equal(
      new BidSlot(SeatPosition.Left, 1, "BEN", "2"),
      new BidSlot(SeatPosition.Top, 2, "CY", "PASS", Passed: true),
      new BidSlot(SeatPosition.Right, 3, "DEE", "3", High: true),
      new BidSlot(SeatPosition.Bottom, 0, "YOU", null, Next: "YOUR BID"));

  [Fact]
  public void NameTheNextBidderInTheirEmptySpot() =>
    TableView.For(AnasBidToBeatThree(), Ben).BidSlots.Last().Should().Be(new BidSlot(SeatPosition.Right, 0, "ANA", null, Next: "ANA BIDS NEXT"));

  [Fact]
  public void CrownYourTeamsHighBidAsOurs() =>
    TableView.For(Bidding(dealer: 3, current: 1, (0, Bid.Four)), Ana).BidSlots.First()
      .Should().Be(new BidSlot(SeatPosition.Bottom, 0, "YOU", "4", High: true, Us: true));

  [Theory]
  [InlineData(Bid.Hoss, "HOSS")]
  [InlineData(Bid.DoubleHoss, "DOUBLE HOSS")]
  public void WriteAHossInWords(Bid bid, string text) =>
    TableView.For(Bidding(dealer: 0, current: 0, (1, bid)), Ana).BidSlots.First().Bid.Should().Be(text);

  /// <summary>After a Hoss an opponent may bid twice: the spot shows the later one, and the seat still to answer an empty one.</summary>
  [Fact]
  public void LayAnOpponentsAnswerToAHossOverItsEarlierBid() =>
    TableView.For(Bidding(dealer: 1, current: 1, (2, Bid.Two), (3, Bid.Three), (0, Bid.Hoss), (1, Bid.Pass), (3, Bid.Pass)), Ana)
      .BidSlots.Where(s => s.Seat is 0 or 3).Should().Equal(
        new BidSlot(SeatPosition.Right, 3, "DEE", "PASS", Passed: true),
        new BidSlot(SeatPosition.Bottom, 0, "YOU", "HOSS", High: true, Us: true));

  [Fact]
  public void LayNoBidsBeforeTheFirstButTheFirstBiddersSpot() =>
    TableView.For(Bidding(dealer: 3, current: 0), Ana).BidSlots.Should().Equal(new BidSlot(SeatPosition.Bottom, 0, "YOU", null, Next: "YOUR BID"));

  [Theory]
  [InlineData(GameStage.SelectingTrump)]
  [InlineData(GameStage.Exchanging)]
  [InlineData(GameStage.Playing)]
  public void GatherTheBidsToTheWinnerOnceBiddingIsOver(GameStage stage)
  {
    var view = TableView.For(Bidding(dealer: 3, current: 3, (0, Bid.Two), (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Three)) with
    {
      Stage = stage,
      WinningBid = new(4, 3, Bid.Three),
    }, Ana);

    view.BidSlots.Select(s => (s.Seat, s.Bid, s.High, s.Next)).Should().Equal((0, "2", false, null), (1, "PASS", false, null), (2, "PASS", false, null), (3, "3", true, null));
    view.BidsGatherTo.Should().Be(SeatPosition.Right);
  }

  [Fact]
  public void GatherNoBidsWhileBidsGoRound() =>
    TableView.For(AnasBidToBeatThree(), Ana).BidsGatherTo.Should().BeNull();

  [Theory]
  [InlineData(GameStage.Lobby)]
  [InlineData(GameStage.ReadyToDeal)]
  public void LayNoBidsOutsideAHand(GameStage stage) =>
    TableView.For(AnasBidToBeatThree() with { Stage = stage }, Ana).BidSlots.Should().BeEmpty();

  [Theory]
  [InlineData(GameStage.SelectingTrump)]
  [InlineData(GameStage.Exchanging)]
  [InlineData(GameStage.Playing)]
  public void TagTheBidWinnerOnceTheBidsAreGathered(GameStage stage)
  {
    var view = TableView.For(AnasBidToBeatThree() with { Stage = stage, WinningBid = new(4, 3, Bid.Three) }, Ana);

    Enumerable.Range(0, 4).Select(view.WinningBidTag).Should().Equal(null, null, null, "bid 3");
  }

  [Fact]
  public void TagNoBidWinnerWhileBidsGoRound() =>
    Enumerable.Range(0, 4).Select(TableView.For(AnasBidToBeatThree(), Ana).WinningBidTag).Should().AllSatisfy(t => t.Should().BeNull());

  [Fact]
  public void AskTheBidderToBeatTheHighBid() =>
    TableView.For(AnasBidToBeatThree(), Ana).Status.Detail.Should().Be("Beat 3");

  [Fact]
  public void AskTheFirstBidderForABid() =>
    TableView.For(Bidding(dealer: 3, current: 0), Ana).Status.Line.Should().Be("YOUR BID");

  [Fact]
  public void TellTheStuckDealerToBid() =>
    TableView.For(Bidding(dealer: 0, current: 0, (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Pass)), Ana).Status.Detail
      .Should().Be("Everyone passed. You must bid.");

  [Fact]
  public void AskTheDealerToOvercallTheOtherTeamsHoss() =>
    TableView.For(Bidding(dealer: 0, current: 0, (1, Bid.Hoss)), Ana).Status.Detail.Should().Be("Overcall or pass");

  [Fact]
  public void AskEveryoneButTheCallerOfAHossAtTheSameTime()
  {
    foreach (var (player, seat, detail) in new[] { (Ana, 0, "Overcall or pass"), (Ben, 1, "Take it over or pass"), (Cy, 2, "Overcall or pass") })
    {
      var view = TableView.For(EveryoneAskedAboutDeesHoss(current: seat), player);

      (view.IsMyBid, view.Status.Line, view.Status.Detail).Should().Be((true, "YOUR BID", detail));
      view.LegalBids.Should().Equal(Bid.Pass, Bid.DoubleHoss);
      view.BidSlots.Where(s => s.Next is not null).Select(s => s.Seat).Should().BeEquivalentTo([0, 1, 2]);
    }
  }

  [Fact]
  public void SayWhoIsStillToAnswerAHoss()
  {
    var caller = TableView.For(EveryoneAskedAboutDeesHoss(current: 0), Dee);
    var answered = TableView.For(Bidding(dealer: 0, current: 0, (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Hoss), (1, Bid.Pass)) with { AskedSeats = [0, 2] }, Ben);

    (caller.IsMyBid, caller.Status.Line).Should().Be((false, "Waiting for everyone to bid"));
    (caller.IsTurn(0), caller.IsTurn(1), caller.IsTurn(2), caller.IsTurn(3)).Should().Be((true, true, true, false));
    (answered.IsMyBid, answered.Status.Line).Should().Be((false, "Waiting for Ana and Cy to bid"));
  }

  [Fact]
  public void OfferToTakeOverAPartnersDoubleHoss()
  {
    var view = TableView.For(Bidding(dealer: 0, current: 0, (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Hoss), (2, Bid.DoubleHoss)) with { AskedSeats = [0] }, Ana);

    view.LegalBids.Should().Equal(Bid.Pass, Bid.DoubleHoss);
    view.Status.Detail.Should().Be("Take it over or pass");
  }

  /// <summary>The last Double Hoss gets it, so it is the one crowned, whoever called one before.</summary>
  [Fact]
  public void CrownTheLastDoubleHoss()
  {
    var view = TableView.For(Bidding(dealer: 0, current: 0, (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Hoss), (2, Bid.DoubleHoss), (1, Bid.DoubleHoss)) with { AskedSeats = [0] }, Ana);

    view.BidSlots.Single(s => s.High).Seat.Should().Be(1);
    view.Status.Detail.Should().Be("Overcall or pass", "Ben took it from Cy, Ana's partner");
  }

  [Fact]
  public void SayWhoIsBiddingToEveryoneElse() =>
    TableView.For(AnasBidToBeatThree(), Ben).Status.Line.Should().Be("Waiting for Ana to bid");
}
