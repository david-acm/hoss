using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.FirstGame;
using Hoss.Ui.Table;
using Hoss.Ui.Text;

namespace Hoss.Tests.FirstGame;

/// <summary>What makes the first game easy to follow: one thing to tap a step, a move the table allows, few words, and no hurry.</summary>
public sealed class FirstGameScriptShould
{
  private static IReadOnlyList<FirstGameMission> Missions => FirstGameScript.Missions;

  private static IEnumerable<FirstGameStep> Steps => Missions.SelectMany(m => m.Steps);

  /// <summary>The steps, each answer's own among them, after either first card.</summary>
  private static IReadOnlyList<FirstGameStep> Every { get; } =
    [.. new[] { FirstGameTake.Written, FirstGameTake.KingFirst }.SelectMany(FirstGameScript.MissionsAfter).SelectMany(m => m.Steps).SelectMany(s => s.Choices.SelectMany(c => c.Aside).Prepend(s))];

  public static TheoryData<string> Languages => new() { "en", "es" };

  private static Words In(string language) => language == "es" ? Words.Spanish : Words.English;

  [Fact]
  public void Ask_for_exactly_one_thing_the_table_allows()
  {
    foreach (var step in Every)
    {
      if (step.Choices.Count > 0)
      {
        new object?[] { step.Card, step.Bid, step.Suit }.Should().OnlyContain(x => x == null, "the learner chooses at {0}", step);
        step.Choices.Should().HaveCountGreaterThan(1).And.OnlyContain(c => (step.Tap == FirstGameTap.Card ? c.Card != null : c.Bid != null));
        continue;
      }
      new object?[] { step.Card, step.Bid, step.Suit }.Count(x => x is not null).Should()
        .Be(step.Tap is FirstGameTap.Card or FirstGameTap.Bid or FirstGameTap.Suit ? 1 : 0, "at {0}", step);
      var game = FirstGameTable.At(step.Moment, "Ann");
      if (step.Card is { } card)
        game.LegalPlays.Should().Contain(card, "at {0}", step);
      if (step.Bid is { } bid)
        game.LegalBids.Should().Contain(bid, "at {0}", step);
      if (step.Tap == FirstGameTap.Suit)
        game.Stage.Should().Be(GameStage.SelectingTrump);
    }
  }

  [Fact]
  public void Make_each_move_that_was_tapped_and_never_go_back()
  {
    foreach (var steps in Missions.Select(m => m.Steps))
      foreach (var (step, next) in steps.Zip(steps.Skip(1)))
      {
        next.Moment.Hand.Should().Be(step.Moment.Hand, "a mission stays at one hand");
        (next.Moment.Moves - step.Moment.Moves).Should().BeInRange(0, 1, "a card, a bid or a deal at a time, at {0}", step);
        if (step.Tap is FirstGameTap.Card or FirstGameTap.Bid or FirstGameTap.Suit)
          (next.Moment with { Held = false }).Should().Be(step.Moment with { Moves = step.Moment.Moves + 1 });
      }
  }

  /// <summary>David's ask: the lesson was too long at 62 taps. Each mission is a few, and the page says how many.</summary>
  [Fact]
  public void Be_short()
  {
    Missions.Select(m => m.Number).Should().Equal(1, 2, 3, 4, 5);
    Missions.Select(m => m.Taps).Should().Equal(6, 6, 8, 5, 6);
    FirstGameScript.MissionsAfter(FirstGameTake.KingFirst).Select(m => m.Taps).Should().Equal(Missions.Select(m => m.Taps));
  }

  /// <summary>The bar fills by one a tap, from the first screen's two in the first mission, and is a tap short of full at the last.</summary>
  [Fact]
  public void Count_the_taps_as_they_are_made()
  {
    foreach (var mission in Missions)
    {
      var made = mission.Steps.Select((step, at) => (step, at)).Where(s => s.step.Tap is not null).SelectMany(s => s.step.Tap == FirstGameTap.Bid && s.step.Choices.Count > 0
        ? new[] { mission.TapsBefore(new(s.at)), mission.TapsBefore(new(s.at, 1, 0)) }
        : [mission.TapsBefore(new(s.at))]);
      made.Should().Equal(Enumerable.Range(mission.Before, mission.Taps - mission.Before), "mission {0}", mission.Number);
    }
  }

  [Fact]
  public void Begin_the_second_mission_where_the_first_one_ended()
  {
    var (first, second) = (Missions[0].Steps[^1].Moment, Missions[1].Steps[0].Moment);

    second.Should().Be(first with { Held = false });
  }

  [Theory]
  [MemberData(nameof(Languages))]
  public void Say_little_at_a_time(string language)
  {
    var words = In(language).FirstGame;
    foreach (var line in Every.Where(s => s.Line is not null).Select(s => Plain(s.Line!(words), In(language).Table)))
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
    Every.Where(s => s.Line is not null).Should().OnlyContain(s => s.Tap != null);
    Every.Where(s => s.Tap == FirstGameTap.Next).Should().OnlyContain(s => s.Line != null && s.Look.Count > 0, "NEXT is for words about something to see");
    Every.Where(s => s.Tap is not null).Should().OnlyContain(s => s.Pause == TimeSpan.Zero);
  }

  /// <summary>What the words name is what glows: every card pointed at is on the table, or in the learner's hand, and named in the words.</summary>
  [Theory]
  [MemberData(nameof(Languages))]
  public void Point_at_what_the_words_say(string language)
  {
    var words = In(language).FirstGame;
    foreach (var step in Every.Where(s => s.Line is not null))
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
    foreach (var step in Every.Where(s => s.Line is not null))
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
    foreach (var (step, next) in Missions.SelectMany(m => m.Steps.Zip(m.Steps.Skip(1))).Where(s => s.First.Tap == FirstGameTap.Card))
      next.Line.Should().BeNull("your own card lands first, at {0}", step);
  }

  /// <summary>Trump gets its name as the 9 beats the king, and shows just then; nobody's promise is on the table in the first hand.</summary>
  [Fact]
  public void Keep_the_first_hands_promise_and_trump_for_later()
  {
    Missions[0].Steps.Should().OnlyContain(s => s.HideTrump && s.HideBid);
    Missions[1].Steps.Should().OnlyContain(s => s.HideBid);
    var named = Missions[1].Steps.ToList().FindIndex(s => s.Line?.Invoke(Words.English.FirstGame).Contains("[TRUMP]") == true);
    Missions[1].Steps[named].HideTrump.Should().BeFalse();
    Missions[1].Steps.Take(named - 1).Should().OnlyContain(s => s.HideTrump);
    Missions.Skip(2).SelectMany(m => m.Steps).Should().OnlyContain(s => !s.HideTrump && !s.HideBid);
  }

  /// <summary>A mission with a deal of its own says its name while the cards are dealt, once, and asks for no tap to go on.</summary>
  [Fact]
  public void Name_the_mission_over_its_deal()
  {
    var titles = Steps.Where(s => s.Title is not null).ToList();

    titles.Select(s => (s.Moment.Hand, s.Title!(Words.English.FirstGame))).Should().Equal((2, "Make a promise"), (4, "Go Hoss"));
    titles.Should().OnlyContain(s => s.Tap == null && s.Line == null && s.Pause >= TimeSpan.FromSeconds(2) && s.Moment.Moves == 1);
  }

  /// <summary>Each game word is named once, in this order, in the mission that its reward is about.</summary>
  [Theory]
  [MemberData(nameof(Languages))]
  public void Name_each_new_word_once(string language)
  {
    var words = In(language).FirstGame;
    var named = Missions.Select(m => string.Join(' ', m.Steps.Where(s => s.Line is not null).SelectMany(s => LessonText.Parts(s.Line!(words))).Where(p => p.Run == LessonRun.Named).Select(p => p.Text)));

    named.Should().Equal(language == "es" ? ["MANO", "TRUMP", "", "HUNDIRSE", "BARS"] : ["TRICK", "TRUMP", "", "SET", "BARS"], "the bid's is in each answer to the learner's promise");
    Missions[2].Steps.Single(s => s.Choices.Count > 0).Choices.Should()
      .OnlyContain(c => LessonText.Parts(c.Aside.Single().Line!(words)).Count(p => p.Run == LessonRun.Named) == 1);
  }

  /// <summary>A mission's name, and its reward's words, in both languages.</summary>
  [Theory]
  [MemberData(nameof(Languages))]
  public void Name_and_reward_every_mission(string language)
  {
    var words = In(language).FirstGame;

    words.MissionNames.Should().HaveCount(Missions.Count).And.OnlyContain(n => n.Length <= 18, "one row beside its stop");
    words.RewardTitles.Should().HaveCount(Missions.Count);
    words.RewardLines.Should().HaveCount(Missions.Count);
  }

  [Theory]
  [InlineData(0, 0, null, false)]   // nothing to tap there
  [InlineData(99, 0, null, false)]
  [InlineData(-1, 0, null, false)]
  [InlineData(5, 1, 0, true)]
  [InlineData(5, 1, 1, false)]
  [InlineData(5, 9, 0, false)]
  public void Find_a_step_by_its_place_and_none_where_there_is_none(int at, int answer, int? aside, bool asks) =>
    (Missions[2].StepAt(new(at, answer, aside))?.Tap is not null).Should().Be(asks);

  [Theory]
  [MemberData(nameof(Languages))]
  public void Say_what_each_word_means(string language)
  {
    var words = In(language).FirstGame;

    words.Learned.Should().HaveCount(6);
    words.Means.Should().HaveCount(6).And.OnlyContain(m => m.Length <= 45, "two rows at most beside the word on a small phone");
  }

  /// <summary>Three times the learner decides (the first card is the first screen's), and the hand goes on as written after any answer.</summary>
  [Fact]
  public void Let_the_learner_choose_and_come_back_to_the_hand()
  {
    foreach (var choices in new[] { FirstGameTake.Written, FirstGameTake.KingFirst }
      .Select(first => FirstGameScript.MissionsAfter(first).SelectMany(m => m.Steps).Where(s => s.Choices.Count > 0).ToList()))
    {
      choices.Select(s => (s.Moment.Hand, s.Tap)).Should().Equal((2, FirstGameTap.Bid), (3, FirstGameTap.Card));
      foreach (var step in choices)
        foreach (var last in step.Choices.Where(c => c.Aside.Count > 0).Select(c => c.Aside[^1]))
        {
          last.Moment.Should().Be(step.Moment, "the hand goes on from where it was");
          last.Tap.Should().NotBeNull();
        }
    }
    FirstGameScript.MissionsAfter(FirstGameTake.KingFirst).Select(m => m.Shape).Should().Equal(Missions.Select(m => m.Shape), "a place saved after one card is good after the other");
  }

  [Fact]
  public void Replay_the_first_hand_as_marbles()
  {
    var hand = FirstGameHand.All[0];
    var marbles = TimelineScript.Whole.Marbles;

    marbles.Where(m => m.Card is not null).Select(m => m.Card).Should().Equal(hand.Tricks.SelectMany(t => t.Cards));
    marbles.Where(m => m is { Lane: TimelineLane.Result, Text: null }).Select(m => m.Ours).Should()
      .Equal(hand.Tricks.Select(t => (bool?)(new Seat(t.Winner).Team == Team.NorthSouth)));
    marbles.Count(m => m is { Lane: TimelineLane.Result, Text: null, Ours: true }).Should().Be(hand.Points, "a kept promise scores its tricks");
    marbles.Select(m => m.Column).Should().BeInAscendingOrder();
  }

  [Fact]
  public void Only_ever_add_marbles_then_laps()
  {
    var (marbles, frames, _) = TimelineScript.Whole;

    frames.Select(f => f.Marbles).Should().BeInAscendingOrder();
    frames[^1].Marbles.Should().Be(marbles.Count);
    frames.SkipWhile(f => f.Ring is null).Count(f => f.Ring is null).Should().Be(0);
    frames.Any(f => f.Ring is not null).Should().BeTrue();
    frames.Where(f => f.Ring is not null).Select(f => f.Ring!.Laps).Should().BeInAscendingOrder();
    frames[0].Line.Should().NotBeNull("the words on screen are the timeline's own from the start");
  }

  [Fact]
  public void End_the_whole_timeline_at_the_lessons_score_then_at_31()
  {
    var rings = TimelineScript.Whole.Frames.Where(f => f.Ring is not null).Select(f => f.Ring!).ToList();

    var quick = rings.Single(r => r is { Full: false, Won: true });
    (quick.Laps, quick.Us, quick.Them).Should().Be((4, FirstGameHand.All[^1].Totals.Us, FirstGameHand.All[^1].Totals.Them));
    rings[^1].Should().Match<TimelineRing>(r => r.Won && r.Us >= GameScore.WinningScore);
  }
}
