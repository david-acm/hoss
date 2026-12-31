using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.FirstGame;
using Hoss.Ui.Table;
using Hoss.Ui.Text;

namespace Hoss.Tests.FirstGame;

/// <summary>What makes the first game easy to follow: one thing to tap a step, a move the table allows, few words, and no hurry.</summary>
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
        (next.Moment with { Held = false }).Should().Be(step.Moment with { Moves = step.Moment.Moves + 1 });
    }
    Steps[^1].Tap.Should().Be(FirstGameTap.End);
  }

  [Theory]
  [MemberData(nameof(Languages))]
  public void Say_little_at_a_time(string language)
  {
    var words = In(language).FirstGame;
    foreach (var line in Steps.Where(s => s.Line is not null).Select(s => Plain(s.Line!(words), In(language).Table)))
    {
      line.Should().NotContain("\n");
      line.Length.Should().BeLessThanOrEqualTo(76, "three rows on a small phone: {0}", line);
    }
  }

  /// <summary>The line as it reads, each card by its name: "Tap your Ace of ♦."</summary>
  private static string Plain(string line, TableWords words) =>
    string.Concat(LessonText.Parts(line).Select(p => p.Card is { } card ? CardText.NameWithSign(card, words).TrimEnd('\ufe0e') : p.Text));

  /// <summary>Nothing to read goes by itself: words come with a tap, a card's or NEXT's.</summary>
  [Fact]
  public void Let_the_learner_go_on()
  {
    Steps.Where(s => s.Line is not null).Should().OnlyContain(s => s.Tap != null);
    Steps.Where(s => s.Tap == FirstGameTap.Next).Should().OnlyContain(s => s.Line != null && s.Look.Count > 0, "NEXT is for words about something to see");
    Steps.Where(s => s.Tap is not null).Should().OnlyContain(s => s.Pause == TimeSpan.Zero);
  }

  /// <summary>What the words name is what glows: every card pointed at is on the table, or in the learner's hand, and named in the words.</summary>
  [Theory]
  [MemberData(nameof(Languages))]
  public void Point_at_what_the_words_say(string language)
  {
    var words = In(language).FirstGame;
    foreach (var step in Steps.Where(s => s.Line is not null))
    {
      var parts = LessonText.Parts(step.Line!(words));
      parts.Count(p => p.From).Should().Be(1, "the finger starts from one place: {0}", step.Line!(words));
      var game = FirstGameTable.At(step.Moment, "Ann");
      var seen = game.Hand.Concat(game.CurrentTrick?.Plays.Select(p => p.Card) ?? []).ToList();
      var looks = step.Look.Select(l => l.Card).OfType<Card>().ToList();
      looks.Should().BeSubsetOf(seen, "at {0}", step);
      var named = parts.Select(p => p.Card).OfType<Card>().ToList();
      named.Should().BeSubsetOf(seen, "at {0}", step);
      named.Should().BeSubsetOf([.. looks, .. step.Card is { } card ? [card] : Array.Empty<Card>()], "a card in the words glows: {0}", step.Line!(words));
      if (step.Card is { } tapped)
        parts.Single(p => p.From).Card.Should().Be(tapped, "the finger goes from the card's name to the card");
    }
  }

  /// <summary>A suit's sign always stands before its name, so a screen reader may leave the sign out; a red suit's name is red.</summary>
  [Theory]
  [MemberData(nameof(Languages))]
  public void Name_every_suit_beside_its_sign(string language)
  {
    var words = In(language);
    foreach (var step in Steps.Where(s => s.Line is not null))
    {
      var parts = LessonText.Parts(step.Line!(words.FirstGame));
      foreach (var (sign, i) in parts.Select((p, i) => (p, i)).Where(p => p.p.Run == LessonRun.Suit))
      {
        parts[i + 1].Text.Should().Be("\u00a0", step.Line!(words.FirstGame));
        parts[i + 2].Run.Should().Be(sign.Text is "♥" or "♦" ? LessonRun.Red : LessonRun.Text, step.Line!(words.FirstGame));
      }
    }
  }

  [Fact]
  public void Read_the_marks()
  {
    LessonText.Parts("{u:Ada} has a {10H=}, a ♥ {r:heart}: [TRUMP]!").Should().Equal(
      new(LessonRun.Us, "Ada"), new(LessonRun.Text, " has a "), new(LessonRun.Card, "10H", Card.Parse("10H"), From: true), new(LessonRun.Text, ", a "),
      new(LessonRun.Suit, "♥"), new(LessonRun.Text, "\u00a0"), new(LessonRun.Red, "heart"), new(LessonRun.Text, ": "),
      new(LessonRun.Named, "TRUMP"), new(LessonRun.Text, "!"));
    LessonText.Parts("{t=Bix} in {p=your hand}").Should().Equal(
      new LessonPart(LessonRun.Them, "Bix", From: true), new LessonPart(LessonRun.Text, " in "), new LessonPart(LessonRun.Text, "your hand", From: true));
  }

  /// <summary>The others play one after another, and a card lands before the words say what it did.</summary>
  [Fact]
  public void Give_every_move_its_time()
  {
    Steps.Where(s => s.Tap is null).Should().OnlyContain(s => s.Pause > TimeSpan.FromMilliseconds(500));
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

  /// <summary>Every hand says what it is about while its cards are dealt, once, and asks for no tap to go on.</summary>
  [Fact]
  public void Open_every_hand_with_its_title()
  {
    var titles = Steps.Where(s => s.Title is not null).ToList();

    titles.Select(s => (s.Moment.Hand, s.Title!(Words.English.FirstGame))).Should()
      .Equal((1, "Win tricks"), (2, "Make a promise"), (3, "Break their promise"), (4, "Go for all six"));
    titles.Should().OnlyContain(s => s.Tap == null && s.Line == null && s.Pause >= TimeSpan.FromSeconds(2));
    titles.Where(s => s.Moment.Hand > 1).Should().OnlyContain(s => s.Moment.Moves == 1, "the deal is the hand's first move");
    Steps[0].Title.Should().NotBeNull("the first hand is dealt already, so its title comes before anything else");
  }

  /// <summary>Every hand's score has one line to remember; the first hand's recap is the timeline after it.</summary>
  [Fact]
  public void End_every_hand_with_a_recap()
  {
    var scores = Steps.Where(s => s.Score is not null).ToList();

    scores.Select(s => s.Score!.Recap?.Invoke(Words.English.FirstGame)).Should()
      .Equal(null, "The highest bid picks trump.", "A team that is set loses what it bid.", "A Hoss is all six tricks, without your partner.");
    Steps[Steps.ToList().IndexOf(scores[0]) + 1].Tap.Should().Be(FirstGameTap.Timeline);
  }

  [Theory]
  [MemberData(nameof(Languages))]
  public void Say_what_each_word_means(string language)
  {
    var words = In(language).FirstGame;

    words.Learned.Should().HaveCount(6);
    words.Means.Should().HaveCount(6).And.OnlyContain(m => m.Length <= 45, "two rows at most beside the word on a small phone");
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
