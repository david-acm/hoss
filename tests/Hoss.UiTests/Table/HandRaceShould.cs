using Hoss.Domain;
using Hoss.Ui.Table;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>The hand as a race for its six tricks: one line that the bidders fill up to and the defenders cross.</summary>
public sealed class HandRaceShould
{
  private const int Ana = 1;
  private const int Ben = 2;

  [Theory]
  [InlineData(true, Bid.Four, 4)]
  [InlineData(true, Bid.One, 1)]
  [InlineData(true, Bid.Hoss, 6)]
  [InlineData(true, Bid.DoubleHoss, 6)]
  [InlineData(false, Bid.Four, 2)]
  [InlineData(false, Bid.One, 5)]
  [InlineData(false, Bid.Hoss, 0)]
  public void DrawTheLineWhereTheBidIsReachedFromTheBiddersEnd(bool ours, Bid bid, int line)
  {
    new HandRace(ours, bid, Us: 0, Them: 0).Line.Should().Be(line);
  }

  [Theory]
  [InlineData(true, Bid.Four, 2, 1, 2, 3)]
  [InlineData(true, Bid.Five, 3, 1, 2, 2)]     // no room to miss
  [InlineData(false, Bid.Four, 1, 3, 1, 2)]
  [InlineData(true, Bid.Hoss, 3, 0, 3, 3)]
  [InlineData(true, Bid.Three, 4, 0, 0, 2)]    // past the bid: never below zero
  public void CountWhatTheBiddersStillNeedAndWhatIsLeftToPlay(bool ours, Bid bid, int us, int them, int more, int left)
  {
    var race = new HandRace(ours, bid, us, them);

    (race.More, race.Left).Should().Be((more, left));
  }

  [Theory]
  [InlineData(true, Bid.Four, 3, 2, false, false)]
  [InlineData(true, Bid.Four, 4, 1, true, false)]
  [InlineData(true, Bid.Four, 2, 3, false, true)]
  [InlineData(false, Bid.Five, 1, 4, false, false)]
  [InlineData(false, Bid.Five, 2, 2, false, true)]
  [InlineData(false, Bid.Five, 1, 5, true, false)]
  [InlineData(true, Bid.Hoss, 5, 0, false, false)]
  [InlineData(true, Bid.DoubleHoss, 6, 0, true, false)]
  [InlineData(false, Bid.DoubleHoss, 1, 3, false, true)]
  public void EndOnTheOneLineForBothTeams(bool ours, Bid bid, int us, int them, bool made, bool set)
  {
    var race = new HandRace(ours, bid, us, them);

    (race.Made, race.Set).Should().Be((made, set));
  }

  /// <summary>Whatever the bid and the tricks: the bidders have made it, are set, or can still make it, and exactly one of them.</summary>
  [Fact]
  public void AgreeWithTheHandsScoreForEveryBidAndEveryCount()
  {
    foreach (var ours in new[] { true, false })
      foreach (var bid in Enum.GetValues<Bid>().Where(b => b != Bid.Pass))
        for (var us = 0; us <= 6; us++)
          for (var them = 0; us + them <= 6; them++)
          {
            var race = new HandRace(ours, bid, us, them);
            var taken = ours ? us : them;
            var because = $"ours {ours}, {bid}, {us}-{them}";

            race.Set.Should().Be(HandScore.IsOver((int)bid, us + them, taken) && HandScore.For(Team.NorthSouth, (int)bid, taken).Points < 0, because);
            (race.Made && race.Set).Should().BeFalse(because);
            if (!race.Made && !race.Set)
              race.More.Should().BeInRange(1, race.Left, because);
          }
  }

  [Fact]
  public void HaveNoRaceBeforeTheBidIsWon()
  {
    TableView.For(Dealt(GameStage.ReadyToDeal), Ana).Race.Should().BeNull("no hand was dealt yet");
    TableView.For(AnasBidToBeatThree(), Ana).Race.Should().BeNull("bids still go round");
  }

  [Fact]
  public void RunFromTheWonBidForEachSide()
  {
    TableView.For(AnasTurnToFollowSpades(), Ana).Race.Should().Be(new HandRace(Ours: true, Bid.Four, Us: 0, Them: 1));
    TableView.For(AnasTurnToFollowSpades(), Ben).Race.Should().Be(new HandRace(Ours: false, Bid.Four, Us: 1, Them: 0), "Ben sees the same race from the other end");
    TableView.For(HossSwap(["JS"]), Ana).Race.Should().Be(new HandRace(Ours: true, Bid.Hoss, Us: 0, Them: 0), "the goal shows before the first card");
  }

  [Fact]
  public void StayAsItEndedUntilTheNextDeal()
  {
    TableView.For(Scored(bidder: 1, bid: Bid.Five, taken: 3, points: -5, played: 5), Ana).Race
      .Should().Be(new HandRace(Ours: false, Bid.Five, Us: 2, Them: 3));
  }

  [Theory]
  [InlineData(true, 6, 6, "WE NEED ALL 6", "NOS FALTAN LAS 6")]
  [InlineData(true, 4, 6, "WE NEED 4 MORE", "NOS FALTAN 4")]
  [InlineData(false, 1, 3, "THEY NEED 1 MORE", "LES FALTA 1")]
  [InlineData(true, 2, 2, "WE NEED THE LAST 2", "NOS FALTAN LAS 2 ÚLTIMAS")]
  [InlineData(false, 1, 1, "THEY NEED THE LAST ONE", "LES FALTA LA ÚLTIMA")]
  public void SayWhatIsStillNeeded(bool us, int more, int left, string english, string spanish)
  {
    Words.English.Table.StillNeed(us, more, left).Should().Be(english);
    Words.Spanish.Table.StillNeed(us, more, left).Should().Be(spanish);
  }
}
