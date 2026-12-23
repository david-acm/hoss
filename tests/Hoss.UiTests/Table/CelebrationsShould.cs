using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// Which celebration a change gets: Ana (player 1, seat 0) and Cy (seat 2) are North-South, Ben (seat 1) and Dee
/// (seat 3) East-West. Hand 9 is 18 (us) to 24 before it is scored.
/// </summary>
public sealed class CelebrationsShould
{
  private const int Ana = 1;

  private static GameResponse LastTrickToPlay() => Playing(["9C"], current: 0, leader: 1, plays: []);

  private static CelebrationCue? For(GameResponse? before, GameResponse after, string? last = null, int? viewer = Ana) =>
    Celebrations.For(before is null ? null : TableView.For(before, viewer), TableView.For(after, viewer), last);

  private static GameResponse Hoss(int bidder, int points, Bid bid = Bid.Hoss) =>
    Scored(bidder: bidder, bid: bid, taken: points > 0 ? 6 : 5, points: points, lone: bidder, northSouth: 18, eastWest: 24);

  [Theory]
  [InlineData(Bid.Hoss, "HOSS!")]
  [InlineData(Bid.DoubleHoss, "DOUBLE HOSS!")]
  public void CelebrateYourHossMade(Bid bid, string label)
  {
    var cue = For(LastTrickToPlay(), Hoss(bidder: 0, points: 12, bid));

    cue.Should().NotBeNull();
    Celebrations.BigWins.Should().Contain(cue!.Name);
    cue.Label.Should().Be(label);
    cue.Hand.Should().Be(9);
  }

  [Fact]
  public void CelebrateSettingTheirHoss()
  {
    For(LastTrickToPlay(), Hoss(bidder: 1, points: -6))!.Label.Should().Be("SET 'EM!");
  }

  [Fact]
  public void CelebrateTheLeadSwingingToYou()
  {
    For(LastTrickToPlay(), Scored(bidder: 0, points: 5, northSouth: 25, eastWest: 24))!.Label.Should().Be("SWING!");
  }

  [Fact]
  public void ThrowTheHandsBestCardsInTrump()
  {
    // Hearts were trump: the right bar, the left bar, then the ace, king, queen and ten of hearts.
    For(LastTrickToPlay(), Hoss(bidder: 0, points: 12))!.Cards.Should().Equal(
      new[] { "JH", "JD", "AH", "KH", "QH", "10H" }.Select(c => new CelebrationCard(CardText.Short(Card.Parse(c)), true)));
  }

  [Theory]
  [InlineData(1, 12)]   // their Hoss made
  [InlineData(0, -6)]   // your Hoss set
  public void NeverCelebrateALoss(int bidder, int points)
  {
    For(LastTrickToPlay(), Hoss(bidder, points)).Should().BeNull();
  }

  [Fact]
  public void KeepAnOrdinaryHandPlain()
  {
    For(LastTrickToPlay(), Scored(bidder: 0, points: 5, northSouth: 23)).Should().BeNull("rarity keeps a celebration special");
  }

  /// <summary>The sixth trick to play with the bid on the line: Ana's Four (or Ben's, with <paramref name="theirs"/>), three to two.</summary>
  private static GameResponse OnTheLine(bool theirs = false) => LastTrickToPlay() with
  {
    WinningBid = theirs ? new BidView(2, 1, Bid.Four) : new BidView(1, 0, Bid.Four),
    TricksTaken = theirs ? new TricksView(NorthSouth: 2, EastWest: 3) : new TricksView(NorthSouth: 3, EastWest: 2),
  };

  [Fact]
  public void CelebrateMakingYourBidOnTheLastTrick()
  {
    var cue = For(OnTheLine(), Scored(bidder: 0, taken: 4, points: 4, northSouth: 22));

    cue.Should().NotBeNull("a hand that came down to its last trick and went your way is worth a celebration (issue 372)");
    Celebrations.BigWins.Should().Contain(cue!.Name);
    cue.Label.Should().Be("MADE IT!");
  }

  [Fact]
  public void CelebrateSettingTheirBidOnTheLastTrick()
  {
    For(OnTheLine(theirs: true), Scored(bidder: 1, taken: 3, points: -4))!.Label.Should().Be("SET 'EM!");
  }

  [Fact]
  public void NeverCelebrateALossOnTheLastTrick()
  {
    For(OnTheLine(), Scored(bidder: 0, taken: 3, points: -4, northSouth: 14)).Should().BeNull();
  }

  [Fact]
  public void StayStillOnTheFirstLook()
  {
    For(null, Hoss(bidder: 0, points: 12)).Should().BeNull();
  }

  [Fact]
  public void LeaveASpectatorOut()
  {
    For(LastTrickToPlay(), Hoss(bidder: 0, points: 12), viewer: null).Should().BeNull();
  }

  [Fact]
  public void CelebrateWinningTheGameWithAGameCelebration()
  {
    var cue = For(LastTrickToPlay(), Won());

    Celebrations.GameWins.Should().Contain(cue!.Name, "the game outranks the Hoss that ended it");
    cue.Label.Should().BeEmpty();
  }

  [Fact]
  public void NeverCelebrateLosingTheGame()
  {
    For(LastTrickToPlay(), Won(Team.EastWest)).Should().BeNull();
  }

  [Fact]
  public void NeverRepeatTheLastOne()
  {
    var first = For(LastTrickToPlay(), Hoss(bidder: 0, points: 12))!.Name;

    For(LastTrickToPlay(), Hoss(bidder: 0, points: 12), last: first)!.Name.Should().NotBe(first);
  }

  [Fact]
  public void PickTheSameOneForTheSameMoment()
  {
    For(LastTrickToPlay(), Hoss(bidder: 0, points: 12))!.Name.Should().Be(For(LastTrickToPlay(), Hoss(bidder: 0, points: 12))!.Name);
  }

  [Fact]
  public void PickEveryOneOfTheListAndNeverTheLast()
  {
    var picks = Enumerable.Range(0, 200).Select(seed => Celebrations.Pick(Celebrations.BigWins, (uint)seed, "stamp")).ToList();

    picks.Should().NotContain("stamp");
    picks.Distinct().Should().BeEquivalentTo(Celebrations.BigWins.Except(["stamp"]));
  }

  [Fact]
  public void HaveNineCelebrations()
  {
    Celebrations.BigWins.Concat(Celebrations.GameWins).Should().HaveCount(9).And.OnlyHaveUniqueItems();
  }
}
