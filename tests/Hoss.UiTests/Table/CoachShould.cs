using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// The LEARN TO PLAY coach: which idea it teaches at the table's moment, one at a time, each once, worded from what
/// actually happened (the deal is random). Ana (seat 0) is the learner.
/// </summary>
public class CoachShould
{
  private const int Ana = 1;

  private static readonly HashSet<CoachTip> None = [];

  private static HashSet<CoachTip> AllBut(CoachTip tip) => [.. Enum.GetValues<CoachTip>().Where(t => t != tip)];

  private static CoachLine? Next(GameResponse game, IReadOnlySet<CoachTip> seen) => Coach.Next(TableView.For(game, Ana), seen);

  private static string Jack(Suit suit) => CardText.Short(new Card(Rank.Jack, suit));

  [Fact]
  public void ExplainBiddingFirstWhileBidsGoRound()
  {
    var line = Next(AnasBidToBeatThree(), None)!;

    line.Tip.Should().Be(CoachTip.Bidding);
    line.Title.Should().Be("BIDDING");
    line.Text.Should().Be("Everyone bids before trump is named: how many of the 6 tricks your team will take with the trump you'd pick. The highest bid names it.");
    line.Last.Should().BeFalse();
  }

  [Fact]
  public void ExplainGoingHossOnYourBidOnceBiddingIsExplained()
  {
    var line = Next(AnasBidToBeatThree(), new HashSet<CoachTip> { CoachTip.Bidding })!;

    line.Tip.Should().Be(CoachTip.Hoss);
    line.Title.Should().Be("GOING HOSS");
    line.Text.Should().Be("HOSS is the big bid: you play alone while your partner sits out, and you must take all 6 tricks. +12 if you do, −12 if not.");
  }

  [Fact]
  public void WaitForYourBidToExplainGoingHoss()
  {
    var someoneElseBids = AnasBidToBeatThree() with { CurrentSeat = 3, Bids = [new(2, 1, Bid.Two), new(3, 2, Bid.Pass)] };

    Next(someoneElseBids, new HashSet<CoachTip> { CoachTip.Bidding }).Should().BeNull();
  }

  [Fact]
  public void ExplainGoingHossWhenSomeoneGoesAlone()
  {
    Next(HossSwap(["JS", "JC", "AS", "KS", "QS", "9H"]), AllBut(CoachTip.Hoss))!.Tip.Should().Be(CoachTip.Hoss);
  }

  [Fact]
  public void TellTheBidWinnerToNameTrump()
  {
    var line = Next(Dealt(GameStage.SelectingTrump, current: 0, hand: ["AH", "JH"]) with { WinningBid = new BidView(Ana, 0, Bid.Three) }, None)!;

    line.Tip.Should().Be(CoachTip.Trump);
    line.Title.Should().Be("NAMING TRUMP");
    line.Text.Should().Be("You won the bid, so you pick trump. Choose the suit you hold most of, counting its jacks.");
  }

  [Fact]
  public void SayWhoNamesTrumpWhenSomeoneElseWonTheBid()
  {
    var line = Next(Dealt(GameStage.SelectingTrump, current: 3, hand: ["AH", "JH"]) with { WinningBid = new BidView(4, 3, Bid.Three) }, None)!;

    line.Text.Should().Be("Dee won the bid, so Dee picks trump.");
  }

  [Theory]
  [InlineData(Suit.Hearts, Suit.Diamonds, "Hearts", "heart")]
  [InlineData(Suit.Clubs, Suit.Spades, "Clubs", "club")]
  public void NameBothBarsOfTheTrumpActuallyNamed(Suit trump, Suit sameColour, string name, string one)
  {
    var line = Next(Playing(["9D"], current: 1, leader: 1, plays: [], trump: trump), None)!;

    line.Tip.Should().Be(CoachTip.Bars);
    line.Title.Should().Be("THE BARS");
    line.Text.Should().Be($"{name} is trump. The right bar, {Jack(trump)}, is the top card; the left bar, {Jack(sameColour)}, is next and counts as a {one}. Then A K Q 10 9.");
  }

  [Fact]
  public void AskYouToFollowTheSuitLedWhenYouCan()
  {
    var line = Next(AnasTurnToFollowSpades(), AllBut(CoachTip.Follow))!;

    line.Tip.Should().Be(CoachTip.Follow);
    line.Title.Should().Be("FOLLOW SUIT");
    line.Text.Should().Be($"{CardText.Symbol(Suit.Spades)} was led, so you must play a {CardText.Symbol(Suit.Spades)}: that's following suit.");
  }

  [Fact]
  public void SayAnyCardGoesWhenYouCantFollow()
  {
    var line = Next(Playing(["JH", "AH", "9C"], current: 0, leader: 1, plays: [(1, "QS")]), AllBut(CoachTip.Follow))!;

    line.Text.Should().Be($"You have no {CardText.Symbol(Suit.Spades)}, so you may play any card. A trump takes the trick; anything else is thrown away.");
  }

  [Fact]
  public void SayAnyCardGoesWithoutATrumpToFollowATrumpLead()
  {
    var line = Next(Playing(["AS", "9C"], current: 0, leader: 1, plays: [(1, "QH")]), AllBut(CoachTip.Follow))!;

    line.Text.Should().Be("You have no trump, so you may play any card; it can't take this trick.");
  }

  [Fact]
  public void WaitForYourTurnToExplainFollowingSuit()
  {
    Next(AnasTurnToFollowSpades() with { CurrentSeat = 3 }, AllBut(CoachTip.Follow)).Should().BeNull();
  }

  [Fact]
  public void ScoreTheHandAsItWentAndEndTheLesson()
  {
    var line = Next(Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5), None)!;

    line.Tip.Should().Be(CoachTip.Scoring);
    line.Title.Should().Be("SCORING");
    line.Text.Should().Be("Your team bid 4 and took 5 tricks: +5. Only the bidding team scores: its tricks if it makes the bid, minus the bid if not. First to 31 wins.");
    line.Last.Should().BeTrue();
  }

  [Fact]
  public void ScoreASetForTheOtherTeam()
  {
    var line = Next(Scored(bidder: 1, bid: Bid.Three, taken: 1, points: -3, played: 5), None)!;

    line.Text.Should().StartWith("Their team bid 3 and took 1 trick: −3.");
  }

  [Fact]
  public void TeachEachIdeaOnce()
  {
    Next(AnasBidToBeatThree(), new HashSet<CoachTip> { CoachTip.Bidding, CoachTip.Hoss }).Should().BeNull();
  }
}
