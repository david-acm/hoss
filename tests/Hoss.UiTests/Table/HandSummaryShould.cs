using Hoss.Domain;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

public sealed class HandSummaryShould
{
  private const int Ana = 1, Ben = 2, Cy = 3;

  [Fact]
  public void CheerWhenOurBidWasMade()
  {
    var summary = HandSummary.For(TableView.For(Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5), Ana))!;

    (summary.HandNumber, summary.Ours, summary.Made).Should().Be((9, true, true));
    (summary.Headline, summary.Points, summary.Line).Should().Be(("WE MADE IT!", "+5", "You bid 4 · took 5"));
  }

  [Fact]
  public void SayWeWereSetWhenOurBidFailed()
  {
    var summary = HandSummary.For(TableView.For(Scored(bidder: 0, bid: Bid.Four, taken: 3, points: -4, northSouth: 14), Ana))!;

    (summary.Ours, summary.Made).Should().Be((true, false));
    (summary.Headline, summary.Points, summary.Line).Should().Be(("SET!", "−4", "You bid 4 · took 3"));
  }

  // Owner decision 12 (2026-12-13): a set hand ends at once, so an ordinary bid set early counts only the tricks played.
  [Fact]
  public void CountOnlyTheTricksPlayedWhenABidIsSetEarly()
  {
    var summary = HandSummary.For(TableView.For(Scored(bidder: 0, bid: Bid.Five, taken: 2, points: -5, played: 4), Ana))!;

    (summary.Headline, summary.Points, summary.Line).Should().Be(("SET!", "−5", "You bid 5 · took 2 of 4"));
  }

  [Fact]
  public void NameThePartnerWhoBidForUs()
  {
    var summary = HandSummary.For(TableView.For(Scored(bidder: 2, bid: Bid.Three, taken: 4, points: 4), Ana))!;

    summary.Line.Should().Be("Cy bid 3 · took 4");
  }

  [Fact]
  public void ReportTheOtherTeamsHandFromOurSide()
  {
    var made = HandSummary.For(TableView.For(Scored(bidder: 1, bid: Bid.Two, taken: 2, points: 2), Ana))!;
    var set = HandSummary.For(TableView.For(Scored(bidder: 3, bid: Bid.Five, taken: 4, points: -5), Ana))!;

    (made.Ours, made.Headline, made.Points, made.Line).Should().Be((false, "THEY MADE IT", "+2", "Ben bid 2 · took 2"));
    (set.Ours, set.Headline, set.Points, set.Line).Should().Be((false, "THEY'RE SET!", "−5", "Dee bid 5 · took 4"));
  }

  [Fact]
  public void SeeTheSameHandFromTheOtherSide()
  {
    var summary = HandSummary.For(TableView.For(Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5), Ben))!;

    (summary.Ours, summary.Headline, summary.Line).Should().Be((false, "THEY MADE IT", "Ana bid 4 · took 5"));
    (summary.ScoreUs, summary.ScoreThem, summary.ChangeUs, summary.ChangeThem).Should().Be((24, 23, 0, 5));
  }

  [Fact]
  public void GiveTheRunningScoreWithThisHandsChangeUsFirst()
  {
    var summary = HandSummary.For(TableView.For(Scored(bidder: 0, points: 5, northSouth: 23, eastWest: 24), Cy))!;

    (summary.ScoreUs, summary.ScoreThem, summary.ChangeUs, summary.ChangeThem).Should().Be((23, 24, 5, 0));
  }

  [Theory]
  [InlineData(Bid.Hoss, 6, 12, "WE MADE IT!", "+12", "Your Hoss · took all 6")]
  [InlineData(Bid.Hoss, 4, -12, "SET!", "−12", "Your Hoss · took 4 of 6")]
  [InlineData(Bid.DoubleHoss, 6, 24, "WE MADE IT!", "+24", "Your Double Hoss · took all 6")]
  public void TellAHossByItsName(Bid bid, int taken, int points, string headline, string sign, string line)
  {
    var summary = HandSummary.For(TableView.For(Scored(bidder: 0, bid: bid, taken: taken, points: points, lone: 0), Ana))!;

    (summary.Headline, summary.Points, summary.Line).Should().Be((headline, sign, line));
  }

  // Owner decision 12: a lone hand stops at the first trick the defenders take, so "of 6" would overstate the tricks played.
  [Theory]
  [InlineData(Bid.Hoss, 0, 1, -12, "Your Hoss · took 0 of 1")]
  [InlineData(Bid.Hoss, 1, 2, -12, "Your Hoss · took 1 of 2")]
  [InlineData(Bid.DoubleHoss, 4, 5, -24, "Your Double Hoss · took 4 of 5")]
  public void CountOnlyTheTricksPlayedWhenAHossStopsEarly(Bid bid, int taken, int played, int points, string line)
  {
    var summary = HandSummary.For(TableView.For(Scored(bidder: 0, bid: bid, taken: taken, points: points, lone: 0, played: played), Ana))!;

    (summary.Headline, summary.Line).Should().Be(("SET!", line));
  }

  [Fact]
  public void NameSomeoneElsesHoss()
  {
    var summary = HandSummary.For(TableView.For(Scored(bidder: 1, bid: Bid.Hoss, taken: 6, points: 12, lone: 1), Ana))!;

    summary.Line.Should().Be("Ben's Hoss · took all 6");
  }

  [Fact]
  public void HaveNothingToSayBeforeAHandIsScored()
  {
    HandSummary.For(TableView.For(Dealt(Hoss.Domain.GameStage.ReadyToDeal, dealer: 0), Ana)).Should().BeNull();
  }

  [Theory]
  [InlineData(5, "+5")]
  [InlineData(-4, "−4")]
  [InlineData(0, "±0")]
  public void SignPointsWithARealMinus(int points, string text)
  {
    HandSummary.Signed(points).Should().Be(text);
  }
}
