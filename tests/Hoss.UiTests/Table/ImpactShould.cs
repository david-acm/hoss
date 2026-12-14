using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// The feedback ladder's verdict for a change, from the viewer's team's side: Ana (player 1, seat 0) and Cy (seat 2)
/// are North-South, Ben (seat 1) and Dee (seat 3) East-West. Hand 9's scores before scoring are 18 (us) to 24.
/// </summary>
public sealed class ImpactShould
{
  private const int Ana = 1;

  private static Impact? Of(GameResponse? before, GameResponse after, int? viewer = Ana) =>
    Impact.For(before is null ? null : TableView.For(before, viewer), TableView.For(after, viewer));

  private static Impact? TrickOf(GameResponse before, GameResponse after) =>
    Impact.OfTrick(TableView.For(before, Ana), TableView.For(after, Ana));

  private static GameResponse LastTrickToPlay() => Playing(["9C"], current: 0, leader: 1, plays: []);

  [Fact]
  public void SayNothingOnTheFirstLook()
  {
    Of(null, Won()).Should().BeNull();
  }

  [Fact]
  public void SayNothingToASpectator()
  {
    Of(LastTrickToPlay(), Won(), viewer: null).Should().BeNull("a spectator gets the taps only");
  }

  [Theory]
  [InlineData(Team.NorthSouth, Side.Good)]
  [InlineData(Team.EastWest, Side.Bad)]
  public void PutTheGameAtTheTop(Team winner, Side side)
  {
    Of(LastTrickToPlay(), Won(winner)).Should().Be(new Impact(Tier.Game, side), "the game outranks the hand that ended it");
  }

  [Fact]
  public void CallYourTeamMakingItsBidAGoodHand()
  {
    Of(LastTrickToPlay(), Scored(bidder: 0, points: 5, northSouth: 23)).Should().Be(new Impact(Tier.Hand, Side.Good));
  }

  [Fact]
  public void CallSettingThemAGoodHand()
  {
    Of(LastTrickToPlay(), Scored(bidder: 1, taken: 2, points: -4, northSouth: 18, eastWest: 20)).Should().Be(new Impact(Tier.Hand, Side.Good));
  }

  [Fact]
  public void CallYourTeamBeingSetABadHand()
  {
    Of(LastTrickToPlay(), Scored(bidder: 0, taken: 2, points: -4, northSouth: 14)).Should().Be(new Impact(Tier.Hand, Side.Bad));
  }

  [Fact]
  public void CallThemMakingTheirBidOnlyALostTrick()
  {
    Of(LastTrickToPlay(), Scored(bidder: 1, points: 4, northSouth: 18, eastWest: 28)).Should().Be(new Impact(Tier.Trick, Side.Bad),
      "the defenders score nothing: not a disaster");
  }

  [Theory]
  [InlineData(0, 12, Side.Good)]    // your Hoss made: all six
  [InlineData(0, -6, Side.Bad)]     // your Hoss set
  [InlineData(1, 12, Side.Bad)]     // their Hoss made
  [InlineData(1, -6, Side.Good)]    // their Hoss set
  public void MakeEveryHossHandBig(int bidder, int points, Side side)
  {
    var scored = Scored(bidder: bidder, bid: Bid.Hoss, taken: points > 0 ? 6 : 5, points: points, lone: bidder, northSouth: 18, eastWest: 24);

    Of(LastTrickToPlay(), scored).Should().Be(new Impact(Tier.Big, side));
  }

  [Fact]
  public void MakeADoubleHossHandBig()
  {
    var scored = Scored(bidder: 0, bid: Bid.DoubleHoss, taken: 6, points: 24, lone: 0, northSouth: 42);

    Of(LastTrickToPlay(), scored).Should().Be(new Impact(Tier.Big, Side.Good));
  }

  [Theory]
  [InlineData(0, 25, 24, Side.Good)]    // 18 to 24, your made bid takes the lead: 25 to 24
  [InlineData(1, 20, 23, Side.Bad)]     // 20 to 18, their made bid takes it: 20 to 23
  public void LiftAHandThatSwingsTheLeadToBig(int bidder, int northSouth, int eastWest, Side side)
  {
    var before = side == Side.Good ? LastTrickToPlay() : LastTrickToPlay() with { Scores = new ScoresView(20, 18) };

    Of(before, Scored(bidder: bidder, points: 5, northSouth: northSouth, eastWest: eastWest)).Should().Be(new Impact(Tier.Big, side));
  }

  [Theory]
  [InlineData(Bid.Hoss, Tier.Hoss)]
  [InlineData(Bid.DoubleHoss, Tier.DoubleHoss)]
  public void BuildAnticipationOnAHossBid(Bid bid, Tier tier)
  {
    var before = Dealt(GameStage.Bidding, dealer: 3, current: 1);
    var after = before with { CurrentSeat = 2, Bids = [new(2, 1, bid)] };

    Of(before, after).Should().Be(new Impact(tier, Side.Good));
  }

  [Fact]
  public void LetAnOrdinaryBidPassQuietly()
  {
    var before = Dealt(GameStage.Bidding, dealer: 3, current: 1);

    Of(before, before with { CurrentSeat = 2, Bids = [new(2, 1, Bid.Three)] }).Should().BeNull();
  }

  [Fact]
  public void CountEveryTrickYourTeamTakes()
  {
    Of(BeforeTrick(), AfterTrick([(1, "AS"), (2, "10H"), (3, "KS"), (0, "9S")], wonBy: 2))
      .Should().Be(new Impact(Tier.Trick, Side.Good), "your partner's trick is your team's");
  }

  [Fact]
  public void CountATrickTheyTakeWhileYourTeamHoldsTheBid()
  {
    Of(BeforeTrick(), AfterTrick([(1, "AS"), (2, "9S"), (3, "KS"), (0, "10S")], wonBy: 1)).Should().Be(new Impact(Tier.Trick, Side.Bad));
  }

  [Fact]
  public void LetATrickTheyTakeOnTheirOwnBidPass()
  {
    var theirs = (GameResponse g) => g with { WinningBid = new BidView(2, 1, Bid.Four) };

    Of(theirs(BeforeTrick()), theirs(AfterTrick([(1, "AS"), (2, "9S"), (3, "KS"), (0, "10S")], wonBy: 1))).Should().BeNull();
  }

  [Fact]
  public void CountYourAceTrumpedEvenOnTheirBid()
  {
    // Ana leads A♠; Ben trumps it with 10♥.
    var theirs = (GameResponse g) => g with { WinningBid = new BidView(2, 1, Bid.Four) };
    var before = Playing(["AS"], current: 0, leader: 0, plays: []) with { WinningBid = new BidView(2, 1, Bid.Four) };

    Of(before, theirs(AfterTrick([(0, "AS"), (1, "10H"), (2, "9S"), (3, "QS")], wonBy: 1))).Should().Be(new Impact(Tier.Trick, Side.Bad));
  }

  [Fact]
  public void FindTheLastTrickOfAScoredHandOnItsOwn()
  {
    var lastTrick = new TrickView(1, [new(1, Card.Parse("AC")), new(2, Card.Parse("10H")), new(3, Card.Parse("KC")), new(0, Card.Parse("9C"))], WonBy: 2);
    var before = Playing(["9C"], current: 0, leader: 1, plays: [(1, "AC"), (2, "10H"), (3, "KC")]);
    var after = Scored(bidder: 0, points: 5) with { LastTrick = lastTrick };

    TrickOf(before, after).Should().Be(new Impact(Tier.Trick, Side.Good));
    Of(before, after).Should().Be(new Impact(Tier.Hand, Side.Good), "the hand is the change's verdict");
  }

  [Fact]
  public void SayNothingWhenNothingChanged()
  {
    var game = BeforeTrick();

    Of(game, game).Should().BeNull();
  }

  /// <summary>Trick 2 of hand 9, hearts trump, Ana's bid of 4: Ben led A♠, Cy and Dee played, Ana to play.</summary>
  private static GameResponse BeforeTrick() =>
    Playing(hand: ["10S", "KS"], current: 0, leader: 1, plays: [(1, "AS"), (2, "9S"), (3, "KS")]);

  private static GameResponse AfterTrick((int Seat, string Card)[] plays, int wonBy) =>
    Playing(hand: ["KS"], current: wonBy, leader: wonBy, plays: [],
      last: new TrickView(plays[0].Seat, [.. plays.Select(p => new PlayView(p.Seat, Card.Parse(p.Card)))], WonBy: wonBy)) with
    {
      TricksTaken = new TricksView(NorthSouth: 1, EastWest: 1),
    };
}
