using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>Which trump the table shows (the watermark, the band on trump cards): only once it is named, until the next deal.</summary>
public sealed class TableViewTrumpShould
{
  private const int Ana = 1;

  [Fact]
  public void ShowNoTrumpWhileBidsGoRound()
  {
    TableView.For(AnasBidToBeatThree(), Ana).TrumpShown.Should().BeNull();
  }

  [Fact]
  public void ShowNoTrumpWhileItIsBeingNamed()
  {
    var naming = Dealt(GameStage.SelectingTrump, current: 0, hand: ["AH"]) with { WinningBid = new BidView(1, 0, Bid.Four) };

    TableView.For(naming, Ana).TrumpShown.Should().BeNull();
  }

  [Fact]
  public void ShowTheTrumpDuringTheSwap()
  {
    TableView.For(HossSwap(["AS"]), Ana).TrumpShown.Should().Be(Suit.Spades);
  }

  [Fact]
  public void ShowTheTrumpWhileTheHandIsPlayed()
  {
    TableView.For(AnasTurnToFollowSpades(), Ana).TrumpShown.Should().Be(Suit.Hearts);
  }

  [Fact]
  public void ShowTheLastHandsTrumpUntilTheNextDeal()
  {
    TableView.For(Scored() with { LastHand = Scored().LastHand! with { Trump = Suit.Diamonds } }, Ana).TrumpShown.Should().Be(Suit.Diamonds);
  }

  [Fact]
  public void ShowNoTrumpBeforeAnyHandWasPlayed()
  {
    TableView.For(Dealt(GameStage.ReadyToDeal, current: 3), Ana).TrumpShown.Should().BeNull();
  }
}
