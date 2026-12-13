using Hoss.Domain;
using Hoss.UiTests.Harness;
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
  public void ChipEachSeatWithItsLatestBid()
  {
    var view = TableView.For(AnasBidToBeatThree() with { CurrentSeat = 3, Bids = [new(2, 1, Bid.Two), new(3, 2, Bid.Pass)] }, Ana);

    (view.BidChip(1), view.BidChip(2), view.BidChip(3)).Should().Be(("2", "PASS", null));
  }

  [Theory]
  [InlineData(Bid.Hoss, "HOSS")]
  [InlineData(Bid.DoubleHoss, "DOUBLE HOSS")]
  public void ChipAHossInWords(Bid bid, string chip) =>
    TableView.For(Bidding(dealer: 0, current: 0, (1, bid)), Ana).BidChip(1).Should().Be(chip);

  [Fact]
  public void NameTheHighBidAndWhoHoldsIt() =>
    TableView.For(AnasBidToBeatThree(), Ana).HighBidLine.Should().Be("3 · DEE");

  [Fact]
  public void CallYourOwnHighBidYours() =>
    TableView.For(Bidding(dealer: 3, current: 1, (0, Bid.Four)), Ana).HighBidLine.Should().Be("4 · YOU");

  [Theory]
  [InlineData(GameStage.Bidding, 0, true)]
  [InlineData(GameStage.SelectingTrump, 0, true)]
  [InlineData(GameStage.Exchanging, 0, true)]
  [InlineData(GameStage.Playing, 0, true)]
  [InlineData(GameStage.Playing, 1, false)]
  [InlineData(GameStage.ReadyToDeal, 0, false)]
  public void KeepTheBidChipsOnTheFeltUntilTheFirstTrickIsTaken(GameStage stage, int taken, bool shown) =>
    TableView.For(AnasBidToBeatThree() with { Stage = stage, TricksTaken = new(taken, 0) }, Ana).ShowsBidChips.Should().Be(shown);

  [Fact]
  public void TagTheBidWinnerOnceTheFirstTrickIsTaken()
  {
    var view = TableView.For(Tables.Playing(hand: ["KS"], current: 0, leader: 1, plays: []) with
    {
      WinningBid = new(4, 3, Bid.Four),
    }, Ana);

    Enumerable.Range(0, 4).Select(view.WinningBidTag).Should().Equal(null, null, null, "bid 4");
  }

  [Fact]
  public void TagNoBidWinnerDuringTheFirstTrick() =>
    TableView.For(Tables.Playing(hand: ["KS"], current: 0, leader: 1, plays: []) with { TricksTaken = new(0, 0), LastTrick = null }, Ana)
      .WinningBidTag(0).Should().BeNull("the chips are still on the felt");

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
