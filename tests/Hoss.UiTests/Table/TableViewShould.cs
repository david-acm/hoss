using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

public sealed class TableViewShould
{
  private const int Ana = 1, Ben = 2;

  [Fact]
  public void SeatTheViewerAtTheBottomWithThePartnerAcrossAndTheNextSeatOnTheLeft()
  {
    var view = TableView.For(AnasTurnToFollowSpades(), Ana);

    Enumerable.Range(0, 4).Select(view.PositionOf).Should()
      .Equal(SeatPosition.Bottom, SeatPosition.Left, SeatPosition.Top, SeatPosition.Right);
    view.PartnerName.Should().Be("Cy");
  }

  [Fact]
  public void TurnTheTableForEachViewer()
  {
    var view = TableView.For(AnasTurnToFollowSpades(), Ben);

    view.PositionOf(1).Should().Be(SeatPosition.Bottom);
    view.PositionOf(3).Should().Be(SeatPosition.Top);
    view.PositionOf(0).Should().Be(SeatPosition.Right);
  }

  [Fact]
  public void PutTheViewersTeamFirstAsUs()
  {
    var ana = TableView.For(AnasTurnToFollowSpades(), Ana);
    var ben = TableView.For(AnasTurnToFollowSpades(), Ben);

    (ana.ScoreUs, ana.ScoreThem, ana.TricksUs, ana.TricksThem).Should().Be((18, 24, 0, 1));
    (ben.ScoreUs, ben.ScoreThem, ben.TricksUs, ben.TricksThem).Should().Be((24, 18, 1, 0));
  }

  [Fact]
  public void OfferOnlyTheCardsThatFollowTheSuitAsked()
  {
    var view = TableView.For(AnasTurnToFollowSpades(), Ana);

    view.Playable.Should().BeEquivalentTo(Cards("KS", "10S"), "the J♦ is the left bar: a heart when hearts are trump");
    view.FollowHint.Should().Be("Follow ♠︎");
  }

  [Fact]
  public void OfferEveryCardToTheLeader()
  {
    var view = TableView.For(Playing(["JH", "KS"], current: 0, leader: 0, plays: []), Ana);

    view.Playable.Should().BeEquivalentTo(Cards("JH", "KS"));
    view.FollowHint.Should().BeNull();
  }

  [Fact]
  public void OfferNothingWhileItIsSomeoneElsesTurn()
  {
    var view = TableView.For(Playing(["JH", "KS"], current: 1, leader: 1, plays: []), Ana);

    view.IsMyTurn.Should().BeFalse();
    view.Playable.Should().BeEmpty();
  }

  [Fact]
  public void SayWhatTheBiddersNeedFromTheViewersSide()
  {
    TableView.For(AnasTurnToFollowSpades(), Ana).Need.Should().Be("NEED 4");
    TableView.For(AnasTurnToFollowSpades(), Ben).Need.Should().Be("THEY NEED 4");
    TableView.For(AnasTurnToFollowSpades() with { WinningBid = new BidView(2, 1, Bid.Hoss) }, Ben).Need.Should().Be("NEED ALL 6");
  }

  [Fact]
  public void NameTheBiddersTargetForTheSheet()
  {
    TableView.For(AnasTurnToFollowSpades(), Ana).NeedSentence.Should().Be("You and Cy need 4 tricks.");
    TableView.For(AnasTurnToFollowSpades(), Ben).NeedSentence.Should().Be("Ana and Cy need 4 tricks.");
    TableView.For(AnasTurnToFollowSpades() with { WinningBid = new BidView(2, 1, Bid.Hoss) }, Ana).NeedSentence
      .Should().Be("Ben plays alone and needs all 6.");
  }

  [Fact]
  public void ListTheBidsInOrderWithTheWinnerMarked()
  {
    var view = TableView.For(AnasTurnToFollowSpades(), Ana);

    view.BidOrder.Should().Be("YOU → BEN → CY → DEE", "Dee deals, so Ana bids first");
    view.Bids.Should().Equal(
      new BidLine("Ben", "2", false), new BidLine("Cy", "pass", false), new BidLine("Dee", "3", false), new BidLine("You", "4", true));
  }

  [Fact]
  public void LayTheTrickOutBySeatWithWhoLedTheCardWinningAndYourEmptySpot()
  {
    var slots = TableView.For(AnasTurnToFollowSpades(), Ana).TrickSlots;

    slots.Should().Equal(
      new TrickSlot(SeatPosition.Left, 1, "BEN · LED", Card.Parse("QS")),
      new TrickSlot(SeatPosition.Top, 2, "CY", Card.Parse("9S"), Ours: true),
      new TrickSlot(SeatPosition.Right, 3, "DEE", Card.Parse("AS"), Tag: "WINNING"),
      new TrickSlot(SeatPosition.Bottom, 0, "YOU", Card: null, Placeholder: true, Ours: true));
  }

  [Fact]
  public void KeepTheTrickJustTakenOnTheTableUntilTheNextCard()
  {
    var view = TableView.For(Playing(["KS"], current: 1, leader: 1, plays: []), Ana);

    view.ShowingLastTrick.Should().BeTrue();
    view.TrickSlots.Should().ContainSingle(s => s.Tag == "WON").Which.Label.Should().Be("BEN · LED");
  }

  [Fact]
  public void SortTheHandWithBothBarsInTheTrumpGroup()
  {
    TableView.For(AnasTurnToFollowSpades(), Ana).Hand.Should().Equal(Cards("JH", "JD", "AH", "KS", "10S"));
  }

  [Theory]
  [InlineData(1, 0, "PICK A CARD TO PLAY")]
  [InlineData(1, 1, "Waiting for Ben to play")]
  [InlineData(2, 0, "Waiting for Ana to play")]
  public void SayWhoseTurnItIs(int viewer, int current, string status)
  {
    TableView.For(AnasTurnToFollowSpades() with { CurrentSeat = current }, viewer).Status.Line.Should().Be(status);
  }

  [Fact]
  public void SayYourTurnToLeadWhenTheTrickIsEmpty()
  {
    TableView.For(Playing(["KS"], current: 0, leader: 0, plays: []), Ana).Status.Line.Should().Be("PICK A CARD TO PLAY");
  }

  [Fact]
  public void SayWhoDeals()
  {
    TableView.For(Dealt(GameStage.ReadyToDeal, dealer: 0), Ana).Status.Line.Should().Be("DEAL");
    TableView.For(Dealt(GameStage.ReadyToDeal, dealer: 3), Ana).Status.Line.Should().Be("Waiting for Dee to deal");
  }

  [Fact]
  public void SayWhenYouSitOut()
  {
    var game = Playing([], current: 1, leader: 1, plays: []) with { SittingOut = 0, LoneSeat = 2 };

    TableView.For(game, Ana).Status.Line.Should().Be("YOU SIT OUT THIS HAND");
  }

  [Fact]
  public void LayTheLastTrickOutAroundTheViewerWithWhoTookIt()
  {
    var view = TableView.For(AnasTurnToFollowSpades(), Ana);

    view.LastTrickSlots.Select(s => (s.Position, s.Card!.ToString(), s.Tag)).Should().Equal(
      (SeatPosition.Left, "AC", "WON"), (SeatPosition.Top, "10C", null), (SeatPosition.Right, "KC", null), (SeatPosition.Bottom, "9C", null));
    view.LastTrickSlots.Select(s => s.Label).Should().Equal("BEN · LED", "CY", "DEE", "YOU");
    view.LastTrickWinner.Should().Be("Ben won with A♣︎");
  }

  [Fact]
  public void SayYouWonTheLastTrickWhenYouDid()
  {
    var game = Playing(["KS"], current: 0, leader: 0, plays: [],
      last: new TrickView(1, [new(1, Card.Parse("9C")), new(2, Card.Parse("10C")), new(3, Card.Parse("KC")), new(0, Card.Parse("AC"))], WonBy: 0));

    TableView.For(game, Ana).LastTrickWinner.Should().Be("You won with A♣︎");
  }

  [Fact]
  public void HaveNoLastTrickBeforeTheFirstIsTaken()
  {
    var view = TableView.For(Dealt(GameStage.Bidding, current: 0), Ana);

    view.LastTrickSlots.Should().BeEmpty();
    view.LastTrickWinner.Should().BeNull();
  }
}
