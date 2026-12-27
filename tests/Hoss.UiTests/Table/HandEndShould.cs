using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using Hoss.Ui.Theme;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// The end of a hand, step by step and with no clock: the last trick goes first, then the summary opens (or the game-won
/// screen comes), and the next deal fades it out. What the page draws of it is GameSummaryShould's, CelebrationShould's
/// and LastTrickOfTheGameShould's.
/// </summary>
public sealed class HandEndShould
{
  private const int Ana = 1, Dee = 4;

  private static readonly StageTiming Timing = StageTiming.For(HossThemes.Default);

  private static readonly TrickView LastTrick =
    new(1, [new(1, Card.Parse("KC")), new(2, Card.Parse("9C")), new(3, Card.Parse("10C")), new(0, Card.Parse("AC"))], WonBy: 0);

  private readonly HandEnd _end = new();

  /// <summary>Hand 9 in play, then scored with its last trick on the felt; Dee deals hand 10.</summary>
  private static GameResponse InPlay => AnasTurnToFollowSpades();

  private static GameResponse ScoredInFront => Scored(dealer: 3) with { LastTrick = LastTrick };

  private static GameResponse NextHand => Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "KS") with { HandNumber = 10 };

  private static GameResponse WonInFront => Won() with { LastTrick = LastTrick };

  private static TableView View(GameResponse game, int playerId = Ana) => TableView.For(game, playerId);

  private HandEndWait? See(GameResponse game, int playerId = Ana) => _end.Follow(View(game, playerId), Timing);

  [Fact]
  public void HaveNoSummaryBeforeAHandIsScored()
  {
    See(Dealt(GameStage.ReadyToDeal, dealer: 0)).Should().BeNull();

    _end.Phase.Should().Be(SummaryPhase.Gone);
    _end.Summary.Should().BeNull();
    _end.Hand.Should().BeNull();
  }

  [Fact]
  public void OpenTheSummaryAtOnceOnATableFoundScored()
  {
    See(ScoredInFront).Should().BeNull("the player did not see the last trick being played");

    _end.Phase.Should().Be(SummaryPhase.Open);
    _end.Summary!.HandNumber.Should().Be(9);
    _end.CountsAfterTrick.Should().BeFalse();
    _end.ShoutsWait.Should().BeFalse();
  }

  [Fact]
  public void OpenTheSummaryAtOnceWhenTheLastTrickIsUnknown()
  {
    See(InPlay);

    See(Scored()).Should().BeNull();

    _end.Phase.Should().Be(SummaryPhase.Open);
  }

  [Fact]
  public void WaitForTheLastTrickOfAHandThatEndedInFrontOfThePlayer()
  {
    See(InPlay);

    See(ScoredInFront).Should().Be(new HandEndWait(HandEndStep.OpenSummary, 9, Timing.Cards.LastTakenTrick));

    _end.Phase.Should().Be(SummaryPhase.Waiting);
    _end.SummaryShows.Should().BeFalse();
    _end.Summary.Should().NotBeNull("the felt already keeps clear for it");
    _end.CountsAfterTrick.Should().BeTrue();
    _end.ShoutsWait.Should().BeTrue();
  }

  [Fact]
  public void OpenTheSummaryOnceTheLastTrickHasGone()
  {
    See(InPlay);
    var wait = See(ScoredInFront)!;

    _end.CarryOn(wait);

    _end.Phase.Should().Be(SummaryPhase.Open);
    _end.SummaryShows.Should().BeTrue();
    _end.ShoutsWait.Should().BeFalse();
    _end.CountsAfterTrick.Should().BeTrue("a count under way keeps its timing");
  }

  /// <summary>A big win's celebration takes the wait's end; the page opens the summary when it is over.</summary>
  [Fact]
  public void KeepWaitingUntilTheCelebrationIsOver()
  {
    See(InPlay);
    var wait = See(ScoredInFront)!;
    _end.StillDue(wait).Should().BeTrue();

    See(ScoredInFront);
    _end.Phase.Should().Be(SummaryPhase.Waiting);

    _end.OpenSummary();
    _end.Phase.Should().Be(SummaryPhase.Open);
  }

  [Fact]
  public void StartNothingAgainWhenTheScoredHandIsReadAgain()
  {
    See(InPlay);
    var wait = See(ScoredInFront)!;

    See(ScoredInFront).Should().BeNull("one wait is running already");
    _end.StillDue(wait).Should().BeTrue();
    _end.CarryOn(wait);
    See(ScoredInFront).Should().BeNull();

    _end.Phase.Should().Be(SummaryPhase.Open);
  }

  [Fact]
  public void StayClosedWhenTheScoredHandIsReadAgain()
  {
    See(Scored());
    _end.CloseSummary();

    See(Scored()).Should().BeNull();

    _end.Phase.Should().Be(SummaryPhase.Gone);
    _end.Hand.Should().Be(9, "CONTINUE still tells the server which hand was read");
  }

  [Fact]
  public void FadeOutWhenTheNextHandIsDealtThenGo()
  {
    See(Scored(dealer: 3));

    var fade = See(NextHand);

    fade.Should().Be(new HandEndWait(HandEndStep.RemoveSummary, 9, Timing.Quick));
    _end.Phase.Should().Be(SummaryPhase.Closing);
    _end.SummaryShows.Should().BeTrue();
    _end.Summary!.HandNumber.Should().Be(9, "it fades as it was");

    _end.CarryOn(fade!);
    _end.Phase.Should().Be(SummaryPhase.Gone);
  }

  [Fact]
  public void FadeOnlyOnceWhenTheDealtHandIsReadAgain()
  {
    See(Scored());
    var fade = See(NextHand)!;

    See(NextHand).Should().BeNull("it is fading already");
    _end.CarryOn(fade);

    See(NextHand).Should().BeNull();
    _end.Phase.Should().Be(SummaryPhase.Gone);
  }

  /// <summary>A player who was away for the bidding comes back to a hand in play: the old summary still goes.</summary>
  [Theory]
  [InlineData(GameStage.SelectingTrump)]
  [InlineData(GameStage.Exchanging)]
  [InlineData(GameStage.Playing)]
  public void FadeOutWhateverStageTheNextHandHasReached(GameStage stage)
  {
    See(Scored());

    See(NextHand with { Stage = stage })!.Then.Should().Be(HandEndStep.RemoveSummary);
  }

  /// <summary>An older view of the same hand arrives late: only the next deal takes the summary away.</summary>
  [Fact]
  public void StayOpenOnAViewOfTheSameHand()
  {
    See(Scored());

    See(InPlay).Should().BeNull();

    _end.Phase.Should().Be(SummaryPhase.Open);
  }

  [Fact]
  public void NeverOpenASummaryTheNextDealOvertook()
  {
    See(InPlay);
    var wait = See(ScoredInFront)!;

    See(NextHand).Should().BeNull("nothing is on screen to fade");
    _end.StillDue(wait).Should().BeFalse();
    _end.CarryOn(wait);
    _end.OpenSummary();   // a celebration that plays on past the deal

    _end.Phase.Should().Be(SummaryPhase.Gone);
  }

  [Fact]
  public void LetTheShoutsGoOnceTheNextDealHasOvertakenTheSummary()
  {
    See(InPlay);
    See(ScoredInFront);

    See(NextHand);

    _end.ShoutsWait.Should().BeFalse("the last trick has left the felt");
  }

  [Fact]
  public void LeaveANewHandsSummaryToItsOwnWait()
  {
    See(InPlay);
    var old = See(ScoredInFront)!;
    See(InPlay with { HandNumber = 10 });
    See(ScoredInFront with { HandNumber = 10, LastHand = ScoredInFront.LastHand! with { HandNumber = 10 } });

    _end.StillDue(old).Should().BeFalse();
    _end.CarryOn(old);

    _end.Phase.Should().Be(SummaryPhase.Waiting);
    _end.Summary!.HandNumber.Should().Be(10);
  }

  [Fact]
  public void NotTakeANewSummaryAwayWithAnOldFade()
  {
    See(Scored());
    var fade = See(NextHand)!;
    See(Scored() with { HandNumber = 10, LastHand = Scored().LastHand! with { HandNumber = 10 } });

    _end.CarryOn(fade);

    _end.Phase.Should().Be(SummaryPhase.Open);
    _end.Summary!.HandNumber.Should().Be(10);
  }

  [Fact]
  public void SayContinueToThoseWhoWaitAndNextHandToTheDealer()
  {
    See(Scored(dealer: 3));

    _end.Continues(View(Scored(dealer: 3), Ana)).Should().BeTrue();
    _end.Continues(View(Scored(dealer: 3), Dee)).Should().BeFalse();
  }

  [Theory]
  [InlineData(Ana, true)]
  [InlineData(Dee, false)]
  public void KeepTheButtonsWordWhileItFades(int playerId, bool continues)
  {
    See(Scored(dealer: 3), playerId);
    See(NextHand with { Dealer = 0 }, playerId);

    _end.Continues(View(NextHand with { Dealer = 0 }, playerId)).Should().Be(continues);
  }

  [Fact]
  public void UnlockOnlyTheHandOnTheSummary()
  {
    See(Scored());

    _end.Unlock(8).Should().BeFalse("a late notice for the hand before");
    _end.Unlocked.Should().BeFalse();
    _end.Unlock(9).Should().BeTrue();
    _end.Unlocked.Should().BeTrue();
  }

  [Fact]
  public void LockAgainForTheNextScoredHand()
  {
    See(Scored());
    _end.Unlock(9);

    See(Scored() with { HandNumber = 10, LastHand = Scored().LastHand! with { HandNumber = 10 } });

    _end.Unlocked.Should().BeFalse();
  }

  [Fact]
  public void HoldTheGameWonScreenForTheGamesLastTrick()
  {
    See(InPlay);

    var wait = See(WonInFront);

    wait.Should().Be(new HandEndWait(HandEndStep.ShowGameWon, Code, Timing.Cards.LastTakenTrick));
    _end.GameWonWaits.Should().BeTrue();
    _end.ShoutsWait.Should().BeTrue();
    _end.CountsAfterTrick.Should().BeTrue();
    _end.Phase.Should().Be(SummaryPhase.Gone, "a won game has no summary of its last hand");
    See(WonInFront).Should().BeNull("one wait is running already");

    _end.CarryOn(wait!);
    _end.GameWonWaits.Should().BeFalse();
    _end.StillDue(wait!).Should().BeFalse();
  }

  [Fact]
  public void ShowAGameFoundWonAtOnce()
  {
    See(WonInFront).Should().BeNull();

    _end.GameWonWaits.Should().BeFalse();
  }

  [Fact]
  public void ShowAGameWonOutOfSightAtOnce()
  {
    See(InPlay);

    See(Won()).Should().BeNull();

    _end.GameWonWaits.Should().BeFalse();
  }

  [Fact]
  public void StartNothingWithoutATable()
  {
    See(InPlay);

    _end.Follow(null, Timing).Should().BeNull();
    See(ScoredInFront).Should().BeNull("the hand did not end in front of the player");

    _end.Phase.Should().Be(SummaryPhase.Open);
  }
}
