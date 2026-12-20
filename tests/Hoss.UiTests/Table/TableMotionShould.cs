using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// What the table animates is read from two views, the one on screen and the one just fetched: a deal, a
/// stage change, bids, the turn, scores and the Hoss hand-over. Nothing here asks the server what happened.
/// </summary>
public sealed class TableMotionShould
{
  private const int Ana = 1;

  private static TableView View(GameResponse game, int playerId = Ana) => TableView.For(game, playerId);

  private static TableMotion Between(GameResponse before, GameResponse after, TableMotion? current = null, int playerId = Ana) =>
    TableMotion.Next(current ?? TableMotion.None, View(before, playerId), View(after, playerId));

  [Fact]
  public void AnimateNothingOnTheFirstViewOfATable()
  {
    var motion = TableMotion.Next(TableMotion.None, null, View(AnasBidToBeatThree()));

    motion.Should().BeEquivalentTo(TableMotion.None);
  }

  [Fact]
  public void DealWhenANewHandArrives()
  {
    var motion = Between(Scored(), Bidding(dealer: 3, current: 0) with { HandNumber = 10 });

    motion.Dealt.Should().BeTrue();
    motion.SceneEntered.Should().BeTrue();
  }

  [Fact]
  public void DealCardsRoundTheTableFromTheDealersLeft()
  {
    var view = View(Bidding(dealer: 3, current: 0));

    TableMotion.DealStep(view, seat: 0, card: 0).Should().Be(0, "Ana sits left of Dee, the dealer");
    TableMotion.DealStep(view, seat: 1, card: 0).Should().Be(1);
    TableMotion.DealStep(view, seat: 3, card: 0).Should().Be(3, "the dealer deals themself last");
    TableMotion.DealStep(view, seat: 0, card: 5).Should().Be(20);
  }

  [Fact]
  public void FlyDealtCardsFromTheDealersSide()
  {
    var view = View(Bidding(dealer: 1, current: 2));   // Ben, on Ana's left, deals

    TableMotion.DealFrom(view, seat: 0).Should().Be((-1, -1), "from Ben on the left, up to Ana at the bottom");
    TableMotion.DealFrom(view, seat: 3).Should().Be((-2, 0), "across the table to Dee on the right");
    TableMotion.DealFrom(view, seat: 1).Should().Be((0, 0.5), "the dealer's own cards rise from in front of them");
  }

  [Fact]
  public void KeepTheDealGoingWhileBidsComeInAndStopItOnceBiddingIsOver()
  {
    var dealt = Bidding(dealer: 3, current: 0) with { HandNumber = 10 };
    var deal = Between(Scored(), dealt);

    var afterABid = Between(dealt, Bidding(dealer: 3, current: 1, (0, Bid.Two)) with { HandNumber = 10 }, deal);
    var naming = Between(dealt, Dealt(GameStage.SelectingTrump, dealer: 3, current: 0, "AH") with { HandNumber = 10 }, afterABid);

    afterABid.Dealt.Should().BeTrue("a bot's bid 800 ms in must not cut the deal short");
    naming.Dealt.Should().BeFalse();
  }

  [Fact]
  public void EnterANewSceneAndActionsWhenTheStageChanges()
  {
    var before = Bidding(dealer: 3, current: 0, (0, Bid.Four), (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Pass));
    var after = before with { Stage = GameStage.SelectingTrump, CurrentSeat = 0, WinningBid = new BidView(1, 0, Bid.Four) };

    var motion = Between(before, after);

    motion.SceneEntered.Should().BeTrue();
    motion.ActionEntered.Should().BeTrue();
  }

  [Fact]
  public void EnterTheActionsWhenTheyChangeWithinAStage()
  {
    var motion = Between(Bidding(dealer: 0, current: 3, (1, Bid.Two), (2, Bid.Pass)), AnasBidToBeatThree());

    motion.SceneEntered.Should().BeFalse();
    motion.ActionEntered.Should().BeTrue("the bid pad comes up for Ana");
  }

  [Fact]
  public void PopEachNewBidAtItsSeatAndRaiseTheHighBid()
  {
    var motion = Between(Bidding(dealer: 0, current: 2, (1, Bid.Two)), AnasBidToBeatThree());

    motion.BidsPlaced.Should().BeEquivalentTo([2, 3]);
    motion.HighBidRaised.Should().BeTrue();
  }

  [Fact]
  public void LeaveTheHighBidAloneOnAPass()
  {
    var motion = Between(Bidding(dealer: 0, current: 2, (1, Bid.Two)), Bidding(dealer: 0, current: 3, (1, Bid.Two), (2, Bid.Pass)));

    motion.BidsPlaced.Should().BeEquivalentTo([2]);
    motion.HighBidRaised.Should().BeFalse();
  }

  [Fact]
  public void MoveTheTurnRingToTheSeatWhoseTurnItIs()
  {
    var motion = Between(Bidding(dealer: 0, current: 2, (1, Bid.Two)), Bidding(dealer: 0, current: 3, (1, Bid.Two), (2, Bid.Pass)));

    motion.TurnArrived.Should().Be(3);
  }

  [Fact]
  public void CountTheScoresUpFromWhereTheyWere()
  {
    var playing = AnasTurnToFollowSpades();   // 18 to 24

    var motion = Between(playing, Scored(points: 5, northSouth: 23, eastWest: 24));

    (motion.ScoreUsFrom, motion.ScoreThemFrom).Should().Be((18, (int?)null));
    motion.BigSwing.Should().BeFalse();
  }

  [Fact]
  public void MakeAHossSwingABigPop()
  {
    var motion = Between(AnasTurnToFollowSpades(), Scored(bid: Bid.Hoss, taken: 6, points: 12, northSouth: 30, lone: 0));

    motion.ScoreUsFrom.Should().Be(18);
    motion.BigSwing.Should().BeTrue();
  }

  [Fact]
  public void SlideTheDiscardAwayWhenTheLonePlayerSwaps()
  {
    var asking = HossSwap(["AS", "KS", "QS", "JC", "9D", "10H"]);
    var asked = HossSwap(["AS", "KS", "QS", "JC", "10H"], new PartnerAsk(PartnerCardRequest.BestOf, Suit.Spades));

    var motion = Between(asking, asked);

    motion.Discarded.Should().Be(Card.Parse("9D"));
  }

  [Fact]
  public void LandThePartnersCardInTheLonePlayersHand()
  {
    var asked = HossSwap(["AS", "KS", "QS", "JC", "10H"], new PartnerAsk(PartnerCardRequest.BestOf, Suit.Spades));
    var playing = Playing(["AS", "KS", "QS", "JS", "JC", "10H"], current: 1, leader: 1, plays: [], trump: Suit.Spades) with
    {
      LoneSeat = 0, SittingOut = 2, ReceivedCard = Card.Parse("JS"), LastTrick = null,
    };

    var motion = Between(asked, playing);

    motion.Received.Should().Be(Card.Parse("JS"));
    motion.HandedOver.Should().BeNull("the lone player sees the card itself arrive, not a face-down one");
  }

  [Fact]
  public void ShowTheOthersAFaceDownCardCrossingFromThePartnerToTheLonePlayer()
  {
    var asked = HossSwap(["9C", "10C"], new PartnerAsk(PartnerCardRequest.BestOf, Suit.Spades));
    var playing = Playing(["9C", "10C"], current: 1, leader: 1, plays: [], trump: Suit.Spades) with
    {
      LoneSeat = 0, SittingOut = 2, LastTrick = null,
    };

    var motion = Between(asked, playing, playerId: 2);   // Ben, on Ana's left

    motion.HandedOver.Should().Be((SeatPosition.Left, SeatPosition.Right), "Ben sees Cy, on his left, hand the card to Ana, on his right");
    motion.Received.Should().BeNull();
  }

  [Fact]
  public void KeepWhatIsAnimatingWhenTheSameTableIsReadAgain()
  {
    var before = Bidding(dealer: 0, current: 2, (1, Bid.Two));
    var after = AnasBidToBeatThree();
    var bids = Between(before, after);

    var again = Between(after, after with { }, bids);

    again.Should().BeEquivalentTo(bids, "a push re-reading the same table must not cut an animation short");
  }

  [Fact]
  public void RevealTheTrumpWhenItIsNamed()
  {
    var naming = Dealt(GameStage.SelectingTrump, current: 0, hand: ["AH"]) with { WinningBid = new BidView(1, 0, Bid.Four) };

    Between(naming, Playing(["AH"], current: 0, leader: 0, plays: [])).TrumpRevealed.Should().BeTrue();
  }

  [Fact]
  public void RevealTheTrumpWhenTheHossSwapStarts()
  {
    var naming = Dealt(GameStage.SelectingTrump, current: 0, hand: ["AH"]) with { WinningBid = new BidView(1, 0, Bid.Hoss) };

    Between(naming, HossSwap(["AS"])).TrumpRevealed.Should().BeTrue();
  }

  [Fact]
  public void RevealNoTrumpOnTheFirstViewOfATable()
  {
    TableMotion.Next(TableMotion.None, null, View(AnasTurnToFollowSpades())).TrumpRevealed.Should().BeFalse();
  }

  [Fact]
  public void KeepTheRevealWhilePlayGoesOnAndTheHandIsScored()
  {
    var naming = Dealt(GameStage.SelectingTrump, current: 0, hand: ["AH"]) with { WinningBid = new BidView(1, 0, Bid.Four) };
    var playing = Playing(["AH"], current: 0, leader: 0, plays: []);
    var revealed = Between(naming, playing);

    var played = Between(playing, playing with { CurrentSeat = 1 }, revealed);

    played.TrumpRevealed.Should().BeTrue("the mark was revealed once and stays as it is; the attribute must not come and go");
  }

  [Fact]
  public void RevealNothingWhileNoTrumpIsShown()
  {
    Between(Bidding(dealer: 0, current: 2, (1, Bid.Two)), AnasBidToBeatThree()).TrumpRevealed.Should().BeFalse();
  }

  [Fact]
  public void ForgetTheRevealWithTheNextDeal()
  {
    var naming = Dealt(GameStage.SelectingTrump, current: 0, hand: ["AH"]) with { WinningBid = new BidView(1, 0, Bid.Four) };
    var revealed = Between(naming, Playing(["AH"], current: 0, leader: 0, plays: []));

    Between(Scored(), Bidding(dealer: 3, current: 0) with { HandNumber = 10 }, revealed).TrumpRevealed.Should().BeFalse();
  }
}
