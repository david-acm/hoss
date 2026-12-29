using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.FirstGame;
using Hoss.Ui.Text;

namespace Hoss.Tests.FirstGame;

/// <summary>What makes the first game easy to follow: one thing to tap a step, a move the table allows, few words, enough time.</summary>
public sealed class FirstGameScriptShould
{
  private static IReadOnlyList<FirstGameStep> Steps => FirstGameScript.Steps;

  public static TheoryData<string> Languages => new() { "en", "es" };

  private static Words In(string language) => language == "es" ? Words.Spanish : Words.English;

  [Fact]
  public void Ask_for_exactly_one_thing_the_table_allows()
  {
    foreach (var step in Steps)
    {
      new object?[] { step.Card, step.Bid, step.Suit }.Count(x => x is not null).Should()
        .Be(step.Tap is FirstGameTap.Card or FirstGameTap.Bid or FirstGameTap.Suit ? 1 : 0, "at {0}", step);
      var game = FirstGameTable.At(step.Moment, "Ann");
      if (step.Card is { } card)
        game.LegalPlays.Should().Contain(card, "at {0}", step);
      if (step.Bid is { } bid)
        game.LegalBids.Should().Contain(bid, "at {0}", step);
      if (step.Tap == FirstGameTap.Suit)
        game.Stage.Should().Be(GameStage.SelectingTrump);
      if (step.Tap == FirstGameTap.Deal)
        game.Stage.Should().Be(GameStage.ReadyToDeal);
    }
  }

  [Fact]
  public void Make_each_move_that_was_tapped_and_never_go_back()
  {
    foreach (var (step, next) in Steps.Zip(Steps.Skip(1)))
    {
      var sameHand = next.Moment.Hand == step.Moment.Hand;
      (next.Moment.Hand - step.Moment.Hand).Should().BeInRange(0, 1);
      if (sameHand)
        (next.Moment.Moves - step.Moment.Moves).Should().BeInRange(0, 1, "a card, a bid or a deal at a time, at {0}", step);
      if (step.Tap is FirstGameTap.Card or FirstGameTap.Bid or FirstGameTap.Suit or FirstGameTap.Deal)
        next.Moment.Should().Be(step.Moment with { Moves = step.Moment.Moves + 1 });
    }
    Steps[^1].Tap.Should().Be(FirstGameTap.End);
  }

  [Theory]
  [MemberData(nameof(Languages))]
  public void Say_little_at_a_time(string language)
  {
    var words = In(language).FirstGame;
    foreach (var line in Steps.Where(s => s.Line is not null).Select(s => s.Line!(words)))
    {
      line.Split('\n').Length.Should().BeLessThanOrEqualTo(2, line);
      line.Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries).Length.Should().BeLessThanOrEqualTo(20, line);
    }
  }

  [Theory]
  [MemberData(nameof(Languages))]
  public void Leave_time_to_read(string language)
  {
    var words = In(language).FirstGame;
    foreach (var line in Steps.Where(s => s.Line is not null).Select(s => s.Line!(words)))
      FirstGameScript.ReadingTime(line).Should().BeGreaterThanOrEqualTo(TimeSpan.FromSeconds(2));
  }

  /// <summary>The others play one after another, and a card lands before the words say what it did.</summary>
  [Fact]
  public void Give_every_move_its_time()
  {
    Steps.Where(s => s.Tap is null && s.Line is null).Should().OnlyContain(s => s.Pause > TimeSpan.FromMilliseconds(500));
    foreach (var (step, next) in Steps.Zip(Steps.Skip(1)).Where(s => s.First.Tap == FirstGameTap.Card))
      next.Line.Should().BeNull("your own card lands first, at {0}", step);
  }

  [Fact]
  public void Keep_the_first_hands_promise_and_trump_for_later()
  {
    var first = Steps.Where(s => s.Moment.Hand == 1).ToList();
    first[0].Should().Match<FirstGameStep>(s => s.HideTrump && s.HideBid);
    first.Single(s => s.Tap == FirstGameTap.Score).Should().Match<FirstGameStep>(s => !s.HideTrump && !s.HideBid);
    Steps.Where(s => s.Moment.Hand > 1).Should().OnlyContain(s => !s.HideTrump && !s.HideBid);
  }

  [Theory]
  [InlineData(1)]
  [InlineData(2)]
  [InlineData(3)]
  [InlineData(4)]
  public void Find_where_a_hand_starts(int hand)
  {
    var at = FirstGameScript.StartOf(hand);

    Steps[at].Moment.Hand.Should().Be(hand);
    if (at > 0)
      Steps[at - 1].Moment.Hand.Should().Be(hand - 1);
  }

  [Fact]
  public void Replay_the_first_hand_as_marbles()
  {
    var hand = FirstGameHand.All[0];
    var marbles = TimelineScript.Marbles;

    marbles.Where(m => m.Card is not null).Select(m => m.Card).Should().Equal(hand.Tricks.SelectMany(t => t.Cards));
    marbles.Where(m => m is { Lane: TimelineLane.Result, Text: null }).Select(m => m.Ours).Should()
      .Equal(hand.Tricks.Select(t => (bool?)(new Seat(t.Winner).Team == Team.NorthSouth)));
    marbles.Count(m => m is { Lane: TimelineLane.Result, Text: null, Ours: true }).Should().Be(hand.Points, "a kept promise scores its tricks");
    marbles.Select(m => m.Column).Should().BeInAscendingOrder();
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Only_ever_add_marbles_then_laps(bool whole)
  {
    var frames = whole ? TimelineScript.Whole : TimelineScript.Short;

    frames.Select(f => f.Marbles).Should().BeInAscendingOrder();
    frames[^1].Marbles.Should().Be(TimelineScript.Marbles.Count);
    frames.SkipWhile(f => f.Ring is null).Should().OnlyContain(f => f.Ring != null);
    frames.Where(f => f.Ring is not null).Select(f => f.Ring!.Laps).Should().BeInAscendingOrder();
    frames[0].Line.Should().NotBeNull("the words on screen are the timeline's own from the start");
  }

  [Fact]
  public void End_the_whole_timeline_at_the_lessons_score_then_at_31()
  {
    var rings = TimelineScript.Whole.Where(f => f.Ring is not null).Select(f => f.Ring!).ToList();

    var quick = rings.Single(r => r is { Full: false, Won: true });
    (quick.Laps, quick.Us, quick.Them).Should().Be((4, FirstGameHand.All[^1].Totals.Us, FirstGameHand.All[^1].Totals.Them));
    rings[^1].Should().Match<TimelineRing>(r => r.Won && r.Us >= GameScore.WinningScore);
  }
}
