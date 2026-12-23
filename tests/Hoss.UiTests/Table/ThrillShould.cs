using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// The table's thrilling moments (issue 372): the music's mood read from one view. Ana (player 1, seat 0) and Cy (seat 2)
/// are North-South, Ben (seat 1) and Dee (seat 3) East-West; Dee deals.
/// </summary>
public sealed class ThrillShould
{
  private const int Ana = 1;

  private static Mood MoodOf(GameResponse game, int? viewer = Ana) => Thrill.MoodOf(TableView.For(game, viewer));

  /// <summary>Ana's team bid <paramref name="bid"/>; after <paramref name="ours"/> + <paramref name="theirs"/> tricks Ben leads.</summary>
  private static GameResponse AfterTricks(int ours, int theirs, Bid bid = Bid.Four, int bidder = 0) =>
    Playing(["9C"], current: 1, leader: 1, plays: []) with
    {
      WinningBid = new BidView(bidder + 1, bidder, bid),
      TricksTaken = new TricksView(NorthSouth: ours, EastWest: theirs),
    };

  private static GameResponse Lone(Bid bid, int ours, int theirs = 0) =>
    AfterTricks(ours, theirs, bid) with { LoneSeat = 0, SittingOut = 2, Bids = [new(1, 0, bid)] };

  [Fact]
  public void StayCalmThroughAnOrdinaryHand()
  {
    MoodOf(Dealt(GameStage.Bidding, dealer: 3, current: 0) with { Bids = [new(2, 1, Bid.Two)] }).Should().Be(Mood.Calm);
    MoodOf(AfterTricks(1, 1)).Should().Be(Mood.Calm);
    MoodOf(AnasTurnToFollowSpades()).Should().Be(Mood.Calm);
    MoodOf(Scored()).Should().Be(Mood.Calm);
  }

  [Theory]
  [InlineData(Bid.Hoss, Mood.Hoss)]
  [InlineData(Bid.DoubleHoss, Mood.DoubleHoss)]
  public void LiftTheMusicFromTheCall(Bid bid, Mood mood)
  {
    var called = Dealt(GameStage.Bidding, dealer: 3, current: 3) with { Bids = [new(2, 1, Bid.Hoss), new(4, 3, bid)] };

    MoodOf(called).Should().Be(mood, "the Hoss lifts the music as it is called");
  }

  [Fact]
  public void KeepAHossLiftedWhileTheDealerMayStillOvercallIt()
  {
    MoodOf(Dealt(GameStage.Bidding, dealer: 3, current: 3) with { Bids = [new(2, 1, Bid.Hoss)] }).Should().Be(Mood.Hoss);
  }

  [Theory]
  [InlineData(GameStage.SelectingTrump, Bid.Hoss, Mood.Hoss)]
  [InlineData(GameStage.Exchanging, Bid.Hoss, Mood.Hoss)]
  [InlineData(GameStage.Playing, Bid.Hoss, Mood.Hoss)]
  [InlineData(GameStage.Playing, Bid.DoubleHoss, Mood.DoubleHoss)]
  public void KeepTheLoneHandLiftedUntilItIsOver(GameStage stage, Bid bid, Mood mood)
  {
    MoodOf(Lone(bid, ours: 2) with { Stage = stage }).Should().Be(mood);
  }

  [Fact]
  public void CalmDownOnceTheLoneHandIsScored()
  {
    MoodOf(Scored(bidder: 0, bid: Bid.Hoss, taken: 6, points: 12, lone: 0)).Should().Be(Mood.Calm);
  }

  [Theory]
  [InlineData(Bid.Hoss)]
  [InlineData(Bid.DoubleHoss)]
  public void GoToTheBrinkOnALoneHandsLastTrick(Bid bid)
  {
    MoodOf(Lone(bid, ours: 5)).Should().Be(Mood.Brink, "the sixth trick makes the lone hand or sets it");
  }

  [Theory]
  [InlineData(Bid.Four, 3, 2)]
  [InlineData(Bid.One, 0, 5)]
  [InlineData(Bid.Six, 5, 0)]
  public void GoToTheBrinkWhenTheLastTrickDecidesTheHand(Bid bid, int ours, int theirs)
  {
    MoodOf(AfterTricks(ours, theirs, bid)).Should().Be(Mood.Brink, "winning the last trick makes the bid, losing it sets them");
  }

  [Theory]
  [InlineData(0, Bid.Four, 3, 2, Mood.Brink)]
  [InlineData(1, Bid.Four, 2, 3, Mood.Brink)]
  [InlineData(1, Bid.Four, 1, 4, Mood.Calm)]
  public void ReadTheLastTrickFromTheBiddersSide(int bidder, Bid bid, int northSouth, int eastWest, Mood mood)
  {
    MoodOf(AfterTricks(northSouth, eastWest, bid, bidder)).Should().Be(mood);
  }

  [Theory]
  [InlineData(Bid.Four, 4, 1)]
  [InlineData(Bid.Two, 5, 0)]
  public void StayCalmOnALastTrickPlayedForExtraTricks(Bid bid, int ours, int theirs)
  {
    MoodOf(AfterTricks(ours, theirs, bid)).Should().Be(Mood.Calm, "the bid is made already: the last trick decides nothing");
  }

  [Fact]
  public void StayCalmBeforeTheLastTrick()
  {
    MoodOf(AfterTricks(3, 1)).Should().Be(Mood.Calm, "the fifth trick could make the bid, but losing it sets nobody");
  }

  [Fact]
  public void FeelTheSameMoodAsASpectator()
  {
    MoodOf(AfterTricks(3, 2), viewer: null).Should().Be(Mood.Brink, "the music is the table's, whoever watches");
  }
}
