using Hoss.Domain;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.BiddingTables;

namespace Hoss.UiTests.Table;

public sealed class TableViewBiddingShould
{
  private const int Ana = 1, Ben = 2;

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
  public void TagEachSeatWithItsBidAndStarTheHighOne()
  {
    var view = TableView.For(AnasBidToBeatThree() with { CurrentSeat = 3, Bids = [new(2, 1, Bid.Two), new(3, 2, Bid.Pass)] }, Ana);

    (view.BidTag(1), view.BidTag(2), view.BidTag(3)).Should().Be(("BID 2 ★", "PASS", "—"));
  }

  [Fact]
  public void TagAHoss() =>
    TableView.For(Bidding(dealer: 0, current: 0, (1, Bid.Hoss)), Ana).BidTag(1).Should().Be("HOSS!");

  [Fact]
  public void AskTheBidderToBeatTheHighBid() =>
    TableView.For(AnasBidToBeatThree(), Ana).StatusDetail.Should().Be("Beat 3");

  [Fact]
  public void AskTheFirstBidderForABid() =>
    TableView.For(Bidding(dealer: 3, current: 0), Ana).Status.Should().Be("YOUR BID");

  [Fact]
  public void AskTheDealerToOvercallTheOtherTeamsHoss() =>
    TableView.For(Bidding(dealer: 0, current: 0, (1, Bid.Hoss)), Ana).StatusDetail.Should().Be("Overcall or pass");

  [Fact]
  public void SayWhoIsBiddingToEveryoneElse() =>
    TableView.For(AnasBidToBeatThree(), Ben).Status.Should().Be("Waiting for Ana to bid");
}
