using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using Hoss.Ui.Theme;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// The moments the App Store rating prompt goes by (#303), without a page. Whether it is asked for then (the flag, two
/// finished games, thirty days) is ReviewAskShould's. Ana (seat 0) and Cy are North-South.
/// </summary>
public sealed class RatingMomentsShould
{
  private const int Ana = 1;

  private static readonly StageTiming Timing = StageTiming.For(HossThemes.Default);

  private static readonly TrickView LastTrick =
    new(1, [new(1, Card.Parse("KC")), new(2, Card.Parse("9C")), new(3, Card.Parse("10C")), new(0, Card.Parse("AC"))], WonBy: 0);

  private readonly RatingMoments _moments = new();
  private readonly HandEnd _end = new();
  private readonly CelebrationStage _celebrations = new();
  private TableView? _view;
  private HandEndWait? _wait;

  private static GameResponse InPlay => AnasTurnToFollowSpades();

  private static GameResponse OurHossMade(int hand = 9)
  {
    var scored = Scored(bidder: 0, bid: Bid.Hoss, taken: 6, points: 12, lone: 0, northSouth: 30);
    return scored with { HandNumber = hand, LastHand = scored.LastHand! with { HandNumber = hand } };
  }

  /// <summary>The page takes a view: the hand's end and the celebrations follow it first.</summary>
  private void See(GameResponse game, int? playerId = Ana)
  {
    _view = TableView.For(game, playerId);
    _wait = _end.Follow(_view, Timing);
    _celebrations.Follow(_view, _wait, reactions: true);
  }

  /// <summary>Every moment due now, in order, as the page answers them. It stops at five, so one that never ends fails.</summary>
  private List<RatingMoment> Due()
  {
    var due = new List<RatingMoment>();
    while (due.Count < 5 && _moments.Next(_view!, _end, _celebrations) is { } moment)
      due.Add(moment);
    return due;
  }

  [Fact]
  public void FindNoneMidHand()
  {
    See(InPlay);

    Due().Should().BeEmpty();
  }

  [Fact]
  public void CountAWonGameBeforeItIsAHappyMomentAndEachOnce()
  {
    See(Won());

    Due().Should().Equal(RatingMoment.GameFinished, RatingMoment.GameWon);
    Due().Should().BeEmpty("both were answered");
  }

  [Fact]
  public void WaitForTheWonGamesCelebrationToBeOver()
  {
    See(InPlay);
    See(Won());
    _celebrations.ForTheGame.Should().NotBeNull("the game was won in front of the player");

    Due().Should().Equal(RatingMoment.GameFinished);

    _celebrations.GameDone();
    Due().Should().Equal(RatingMoment.GameWon);
  }

  [Fact]
  public void WaitForTheGamesLastTrickToGo()
  {
    See(InPlay);
    See(Won() with { LastTrick = LastTrick });
    Due().Should().BeEmpty("the last trick is still going to its winner");

    _end.CarryOn(_wait!);

    Due().Should().Equal(RatingMoment.GameFinished);
  }

  [Fact]
  public void CountALostGameWithoutAHappyMoment()
  {
    See(Won(Team.EastWest));

    Due().Should().Equal(RatingMoment.GameFinished);
  }

  [Fact]
  public void FindNoneForSomeoneWatching()
  {
    See(Won(), playerId: null);
    Due().Should().BeEmpty();

    See(OurHossMade(), playerId: null);
    Due().Should().BeEmpty();
  }

  [Fact]
  public void FindNoneForAPlayerWhoLeft()
  {
    var won = Won();

    See(won with { Players = [.. won.Players.Select(p => p.PlayerId == Ana ? p with { Left = true } : p)] });

    _view!.IsAway.Should().BeTrue();
    Due().Should().BeEmpty();
  }

  [Fact]
  public void CountTheNextGameTooButAskAfterOneWonGameOnly()
  {
    See(Won());
    Due();

    See(Won() with { GameId = Code + 1 });

    Due().Should().Equal(RatingMoment.GameFinished);
  }

  [Fact]
  public void FindAHossWeMadeOnceForEachHand()
  {
    See(OurHossMade());
    Due().Should().Equal(RatingMoment.HossMade);
    Due().Should().BeEmpty();

    See(OurHossMade(hand: 11));
    Due().Should().Equal(RatingMoment.HossMade);

    See(OurHossMade(hand: 11) with { GameId = Code + 1 });
    Due().Should().Equal(RatingMoment.HossMade);
  }

  [Fact]
  public void FindNoneOnceTheNextHandIsDealt()
  {
    See(OurHossMade());
    var bidding = TableView.For(Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "KS") with { HandNumber = 10 }, Ana);

    _end.Phase.Should().Be(SummaryPhase.Open, "the hand's end has not taken the deal yet");
    _moments.Next(bidding, _end, _celebrations).Should().BeNull();
  }

  [Fact]
  public void WaitForTheSummaryOfTheHossToOpen()
  {
    See(InPlay);
    See(OurHossMade() with { LastTrick = LastTrick });
    Due().Should().BeEmpty("its last trick is still on the felt");

    _end.OpenSummary();

    Due().Should().Equal(RatingMoment.HossMade);
  }

  [Fact]
  public void FindNoneOnceTheHossesSummaryIsClosed()
  {
    See(OurHossMade());

    _end.CloseSummary();

    Due().Should().BeEmpty();
  }

  [Fact]
  public void FindNoneInAHossTheyMadeOrWeLostOrAnOrdinaryBid()
  {
    foreach (var scored in new[]
    {
      Scored(bidder: 1, bid: Bid.Hoss, taken: 6, points: 12, lone: 1, northSouth: 18, eastWest: 36),
      Scored(bidder: 0, bid: Bid.Hoss, taken: 3, points: -12, lone: 0, northSouth: 6),
      Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5),
    })
    {
      var moments = new RatingMoments();
      var end = new HandEnd();
      var view = TableView.For(scored, Ana);
      end.Follow(view, Timing);

      end.Phase.Should().Be(SummaryPhase.Open);
      moments.Next(view, end, _celebrations).Should().BeNull();
    }
  }
}
