using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using Hoss.Ui.Theme;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// When a celebration gets its turn, step by step and with no clock. Which one it is, is CelebrationsShould's; what the
/// page draws of it is CelebrationShould's.
/// </summary>
public sealed class CelebrationStageShould
{
  private const int Ana = 1;

  private static readonly StageTiming Timing = StageTiming.For(HossThemes.Default);

  private readonly HandEnd _end = new();
  private readonly CelebrationStage _stage = new();

  private static GameResponse InPlay => AnasTurnToFollowSpades();

  /// <summary>Ana went Hoss alone and her A♣ takes the sixth trick.</summary>
  private static GameResponse HossMade => Scored(bidder: 0, bid: Bid.Hoss, taken: 6, points: 12, lone: 0, northSouth: 30) with
  {
    LastTrick = new TrickView(1, [new(1, Card.Parse("KC")), new(3, Card.Parse("10C")), new(0, Card.Parse("AC"))], WonBy: 0),
  };

  private static GameResponse FourMade => Scored(northSouth: 23) with { LastTrick = HossMade.LastTrick };

  /// <summary>What the page does with each view: the hand's end first, then the celebrations with its answer.</summary>
  private HandEndWait? See(GameResponse game, bool reactions = true)
  {
    var view = TableView.For(game, Ana);
    var wait = _end.Follow(view, Timing);
    _stage.Follow(view, wait, reactions);
    return wait;
  }

  [Fact]
  public void WaitForTheLastTrickThenTakeTheFelt()
  {
    See(InPlay);
    var wait = See(HossMade)!;
    _stage.OnTheFelt.Should().BeNull("the last trick is still going to Ana");
    _stage.FeltIsFree.Should().BeFalse("but its turn is next");

    _stage.Start(wait).Should().BeTrue();

    _stage.OnTheFelt!.Label.Should().Be("HOSS!");
    _stage.FeltIsFree.Should().BeFalse();
  }

  [Fact]
  public void HoldTheShoutsOnTheViewBeforeUntilItIsOver()
  {
    See(InPlay);
    var wait = See(HossMade)!;
    _stage.ShoutsHeldOn!.Stage.Should().Be(GameStage.Playing);

    _stage.Start(wait);
    _stage.ShoutsHeldOn.Should().NotBeNull();

    _stage.Done();
    _stage.ShoutsHeldOn.Should().BeNull();
    _stage.OnTheFelt.Should().BeNull();
    _stage.FeltIsFree.Should().BeTrue();
  }

  [Fact]
  public void KeepItsTurnWhenTheScoredHandIsReadAgain()
  {
    See(InPlay);
    var wait = See(HossMade)!;

    See(HossMade).Should().BeNull();

    _stage.ShoutsHeldOn!.Stage.Should().Be(GameStage.Playing);
    _stage.Start(wait).Should().BeTrue();
    _stage.Start(wait).Should().BeFalse("it plays once");
  }

  [Fact]
  public void LeaveAnOrdinaryHandToItsSummary()
  {
    See(InPlay);
    var wait = See(FourMade)!;

    _stage.Start(wait).Should().BeFalse();

    _stage.FeltIsFree.Should().BeTrue();
    _stage.ShoutsHeldOn.Should().BeNull();
  }

  [Fact]
  public void StayOffWithReactionsOff()
  {
    See(InPlay, reactions: false);
    var wait = See(HossMade, reactions: false)!;

    _stage.Start(wait).Should().BeFalse();
    _stage.FeltIsFree.Should().BeTrue();
  }

  [Fact]
  public void SkipABigWinThatEndedOutOfSight()
  {
    See(InPlay);

    See(HossMade with { LastTrick = null }).Should().BeNull();

    _stage.FeltIsFree.Should().BeTrue();
    _stage.ShoutsHeldOn.Should().BeNull();
  }

  [Fact]
  public void SkipABigWinFoundOnOpening()
  {
    See(HossMade);

    _stage.FeltIsFree.Should().BeTrue();
  }

  [Fact]
  public void NotStartOnAnotherHandsWait()
  {
    See(InPlay);
    var wait = See(HossMade)!;

    _stage.Start(wait with { Number = 8 }).Should().BeFalse();
    _stage.Start(wait with { Then = HandEndStep.RemoveSummary }).Should().BeFalse();

    _stage.FeltIsFree.Should().BeFalse("its own wait is still to come");
  }

  private static GameResponse NextDeal => Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "KS") with { HandNumber = 10 };

  /// <summary>The next deal comes before the last trick has gone: the big win still gets its turn, over the new deal.</summary>
  [Fact]
  public void KeepItsTurnWhenTheNextDealOvertakesIt()
  {
    See(InPlay);
    var wait = See(HossMade)!;

    See(NextDeal);

    _stage.ShoutsHeldOn.Should().NotBeNull();
    _stage.Start(wait).Should().BeTrue();
  }

  /// <summary>The table moved further on (the app was away): the big win is old news, and the shouts are free again.</summary>
  [Theory]
  [InlineData("the next hand in play")]
  [InlineData("the next hand scored")]
  [InlineData("a later deal")]
  [InlineData("the game won")]
  public void LoseItsTurnOnceTheTableHasMovedOn(string to)
  {
    See(InPlay);
    var wait = See(HossMade)!;

    See(to switch
    {
      "the next hand in play" => InPlay with { HandNumber = 10 },
      "the next hand scored" => Scored(northSouth: 31) with { HandNumber = 10, LastHand = Scored().LastHand! with { HandNumber = 10 } },
      "a later deal" => NextDeal with { HandNumber = 11 },
      _ => Won(),
    });

    _stage.FeltIsFree.Should().BeTrue();
    _stage.ShoutsHeldOn.Should().BeNull();
    _stage.Start(wait).Should().BeFalse();
  }

  [Fact]
  public void KeepTheGamesForTheGameWonScreen()
  {
    See(InPlay);
    _stage.GameIsDone.Should().BeTrue("nothing to wait for");

    See(Won());

    Celebrations.GameWins.Should().Contain(_stage.ForTheGame!.Name);
    _stage.FeltIsFree.Should().BeTrue("it does not play on the felt");
    _stage.ShoutsHeldOn.Should().BeNull();
    _stage.GameIsDone.Should().BeFalse();

    _stage.GameDone();
    _stage.GameIsDone.Should().BeTrue();
    _stage.ForTheGame.Should().NotBeNull("the screen keeps it, so it never plays twice");
  }

  [Fact]
  public void NeverCelebrateALostGame()
  {
    See(InPlay);

    See(Won(Team.EastWest));

    _stage.ForTheGame.Should().BeNull();
    _stage.GameIsDone.Should().BeTrue();
  }

  [Fact]
  public void NeverPlayTheSameOneTwiceInARow()
  {
    See(InPlay);
    _stage.Start(See(HossMade)!);
    var first = _stage.OnTheFelt!.Name;
    _stage.Done();

    See(InPlay with { HandNumber = 10, LastHand = null });
    _stage.Start(See(HossMade with { HandNumber = 10, LastHand = HossMade.LastHand! with { HandNumber = 10 } })!);

    _stage.OnTheFelt!.Name.Should().NotBe(first);
  }

  [Fact]
  public void DoNothingWithoutATable()
  {
    See(InPlay);

    _stage.Follow(null, null, reactions: true);
    See(HossMade);

    _stage.FeltIsFree.Should().BeTrue("the hand did not end in front of the player");
  }
}
