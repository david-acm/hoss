using Hoss.Domain;
using Hoss.Ui.Components;
using Hoss.Ui.FirstGame;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.FirstGame;

/// <summary>The game as marbles: the recap inside the first game, which plays by itself, and the long one on WATCH, whose words wait for NEXT.</summary>
public sealed class GameTimelineShould : UiTest
{
  private const string Next = "[data-testid=timeline-next]:not([disabled])";

  private const string Done = "[data-testid=timeline-done]:not([disabled])";

  private int _done;

  private IRenderedComponent<GameTimeline> Shown(bool shorter, bool still = false, Words? words = null)
  {
    var script = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-first-game.js");
    script.Mode = JSRuntimeMode.Loose;
    script.Setup<bool>("reducedMotion").SetResult(still);
    return Render<GameTimeline>(p => p.Add(c => c.Short, shorter).Add(c => c.OnDone, () => _done++).AddCascadingValue(words ?? Words.English));
  }

  private void RunToTheEnd(IRenderedComponent<GameTimeline> cut)
  {
    for (var i = 0; i < 80; i++)
    {
      cut.WaitForState(() => Clock.Waiting || cut.FindAll($"{Done}, {Next}").Count > 0, TimeSpan.FromSeconds(10));
      if (cut.FindAll(Done).Count > 0)
        return;
      if (cut.FindAll(Next).Count > 0)
        cut.Find(Next).Click();
      else
        cut.InvokeAsync(() => Clock.Advance(TimeSpan.FromSeconds(10)));
    }
    throw new InvalidOperationException("The timeline never ended.");
  }

  /// <summary>The long one, on its way: the page's WATCH was tapped.</summary>
  private IRenderedComponent<GameTimeline> Watched(bool still = false, Words? words = null)
  {
    var cut = Shown(shorter: false, still, words);
    cut.Find("[data-testid=timeline-watch]").Click();
    cut.WaitForElement(".board");
    return cut;
  }

  [Fact]
  public void PlayTheRecapByItselfThenGoOnToHandThree()
  {
    var cut = Shown(shorter: true);
    var took = TimeSpan.Zero;
    var step = TimeSpan.FromMilliseconds(100);

    while (cut.FindAll(Done).Count == 0)
    {
      cut.WaitForState(() => Clock.Waiting || cut.FindAll(Done).Count > 0, TimeSpan.FromSeconds(10));
      cut.FindAll("[data-testid=timeline-next]").Should().BeEmpty("nothing to tap on the way");
      cut.InvokeAsync(() => Clock.Advance(step));
      took += step;
      took.Should().BeLessThan(TimeSpan.FromSeconds(13));
    }

    took.Should().BeGreaterThan(TimeSpan.FromSeconds(8), "it is about ten seconds");
    TextOf(cut.Find("[data-testid=timeline-words]")).Should().Be("That was one hand. Tap a winning card to see why it won.");
    cut.FindAll(".marble").Should().HaveCount(TimelineScript.Short.Marbles.Count);
    TextOf(cut.Find("[data-testid=timeline-done]")).Should().Be("HAND 3");
    cut.Find("[data-testid=timeline-done]").Click();
    _done.Should().Be(1);
  }

  [Theory]
  [InlineData("en")]
  [InlineData("es")]
  public void SayWhyACardWonAtTheRecapsEnd(string language)
  {
    var cut = Shown(shorter: true, still: true, language == "es" ? Words.Spanish : Words.English);
    cut.WaitForElement(Done);
    var before = TextOf(cut.Find("[data-testid=timeline-words]"));

    cut.FindAll("[data-testid^=timeline-why-]").Should().HaveCount(5, "the tricks in the window with the points");
    Why(cut, TimelineScript.Short.Marbles.First(m => m.Card == Card.Parse("10S"))).Click();

    TextOf(cut.Find("[data-testid=timeline-words]")).Should().NotBe(before).And.Contain("trump", "a ♠ on a trick of hearts");
  }

  /// <summary>With reduced motion there is nothing to wait for: the recap is its last picture.</summary>
  [Fact]
  public void ShowTheRecapAsOneStillPicture()
  {
    var cut = Shown(shorter: true, still: true);

    cut.WaitForElement(Done);

    Clock.Waiting.Should().BeFalse();
    cut.FindAll(".marble").Should().HaveCount(TimelineScript.Short.Marbles.Count);
  }

  [Fact]
  public void WaitForWatchOnTheHowToPlayPageThenPlayTo31()
  {
    var cut = Shown(shorter: false);
    cut.FindAll(".board").Should().BeEmpty();

    cut.Find("[data-testid=timeline-watch]").Click();
    cut.WaitForElement(".board");
    RunToTheEnd(cut);

    TextOf(cut.Find("[data-testid=timeline-words]")).Should().Be("31! That’s the whole game.");
    cut.Find(".score.us .points").TextContent.Should().Contain("31");
    cut.Find("[data-testid=timeline-done]").Click();
    cut.WaitForAssertion(() => cut.Find("[data-testid=game-timeline]").GetAttribute("data-frame").Should().Be("0", "WATCH AGAIN"));
  }

  [Fact]
  public void DrawAMarbleForEveryMove()
  {
    var cut = Watched(still: true);

    while (cut.FindAll(".ring, .broken").Count == 0)
    {
      var at = int.Parse(cut.Find("[data-testid=game-timeline]").GetAttribute("data-frame")!, System.Globalization.CultureInfo.InvariantCulture);
      cut.FindAll(".marble").Should().HaveCount(TimelineScript.Whole.Frames[at].Marbles);
      cut.Find("[data-testid=timeline-next]").Click();
    }
  }

  [Fact]
  public void StandStillWithReducedMotionUntilNext()
  {
    var cut = Shown(shorter: false, still: true);
    cut.Find("[data-testid=timeline-watch]").Click();
    cut.WaitForElement("[data-testid=timeline-next]");
    Clock.Waiting.Should().BeFalse("nothing moves on by itself");

    var said = new List<string>();
    while (cut.FindAll("[data-testid=timeline-next]").Count > 0)
    {
      said.Add(TextOf(cut.Find("[data-testid=timeline-words]")));
      cut.Find("[data-testid=timeline-next]").Click();
    }

    said.Should().OnlyHaveUniqueItems("each NEXT brings new words").And.HaveCount(TimelineScript.Whole.Frames.Count(f => f.Line is not null) - 1);
  }

  [Fact]
  public void PlayTheMarblesButNeverTheWordsByThemselves()
  {
    var cut = Watched();
    cut.WaitForState(() => Clock.Waiting);
    cut.FindAll(Next).Should().BeEmpty("a second tap on the last NEXT skips no words");
    var said = new HashSet<string>();
    // The first frame that another follows without words of its own: the second trick.
    var frames = TimelineScript.Whole.Frames;
    var from = frames.TakeWhile((_, i) => frames[i + 1].Line is not null).Count();
    while (FrameOf(cut) < from)
    {
      cut.InvokeAsync(() => Clock.Advance(TimeSpan.FromSeconds(10)));
      cut.WaitForElement(Next).Click();
      said.Add(TextOf(cut.Find("[data-testid=timeline-words]"))).Should().BeTrue("each NEXT brings new words");
    }

    for (var i = 0; i < 4; i++)
      cut.InvokeAsync(() => Clock.Advance(TimeSpan.FromSeconds(10)));

    FrameOf(cut).Should().Be(from + 1, "the trick after it under the same words, then it waits");
    said.Add(TextOf(cut.Find("[data-testid=timeline-words]"))).Should().BeFalse();
  }

  /// <summary>The long one, standing still, once all six tricks are on the board and it waits for NEXT.</summary>
  private IRenderedComponent<GameTimeline> AtTheSixTricks(Words? words = null)
  {
    var cut = Watched(still: true, words);
    cut.WaitForElement(Next);
    while (cut.FindAll("[data-testid^=timeline-why-]").Count < 6)
      cut.Find(Next).Click();
    return cut;
  }

  private static IEnumerable<TimelineMarble> Winners => TimelineScript.Whole.Marbles.Where(m => m is { Card: not null, Best: true });

  private static AngleSharp.Dom.IElement Why(IRenderedComponent<GameTimeline> cut, TimelineMarble marble) =>
    cut.Find($"[data-testid=timeline-why-{marble.Card}]");

  [Fact]
  public void NameTheHandsPhasesAndLightTheOneTheMarblesAreIn()
  {
    var cut = Watched(still: true);
    cut.WaitForElement(Next);
    var lit = new List<string>();

    while (cut.FindAll(".ring").Count == 0)
    {
      cut.FindAll("[data-testid=timeline-phases] li").Select(TextOf).Should().Equal("DEAL", "BID", "TRUMP", "PLAY", "POINTS");
      var now = cut.FindAll("[data-testid=timeline-phases] [aria-current=step]").Select(TextOf).ToList();
      now.Should().HaveCountLessThanOrEqualTo(1);
      if (now.Count == 1 && lit.LastOrDefault() != now[0])
        lit.Add(now[0]);
      cut.Find("[data-testid=timeline-next]").Click();
    }

    lit.Should().Equal("DEAL", "BID", "TRUMP", "PLAY", "POINTS");
    cut.FindAll("[data-testid=timeline-phases] .done").Should().HaveCount(5, "the hand is over: it is a lap now");
  }

  [Theory]
  [InlineData("en")]
  [InlineData("es")]
  public void SayWhyAWinningCardWonOnATap(string language)
  {
    var words = language == "es" ? Words.Spanish : Words.English;
    var cut = AtTheSixTricks(words);
    var said = new List<string>();

    foreach (var marble in Winners)
    {
      Why(cut, marble).Click();
      said.Add(TextOf(cut.Find("[data-testid=timeline-words]")));
      Why(cut, marble).GetAttribute("aria-pressed").Should().Be("true");
      cut.FindAll(".marble.asked").Should().HaveCount(1);
    }

    said.Should().OnlyContain(s => s.Contains(language == "es" ? "ganó" : "won")).And.OnlyHaveUniqueItems();
  }

  [Fact]
  public void SayThatTrumpBeatTheSuitLed()
  {
    var cut = AtTheSixTricks();
    var trumped = Winners.First(m => Trumps.IsTrump(m.Card!, TimelineScript.Whole.Trump) && !Trumps.IsTrump(TimelineScript.Whole.TrickAt(m.Column)[0], TimelineScript.Whole.Trump));

    Why(cut, trumped).Click();

    TextOf(cut.Find("[data-testid=timeline-words]")).Should().Contain("won: trump beats");
  }

  [Fact]
  public void BringItsWordsBackOnASecondTapOrWithNext()
  {
    var cut = AtTheSixTricks();
    string Said() => TextOf(cut.Find("[data-testid=timeline-words]"));
    var before = Said();
    var first = Winners.First();

    Why(cut, first).Click();
    Said().Should().NotBe(before);
    Why(cut, first).Click();
    Said().Should().Be(before);

    Why(cut, first).Click();
    var why = Said();
    cut.Find(Next).Click();
    Said().Should().NotBe(why).And.NotBe(before);
    cut.FindAll(".marble.asked").Should().BeEmpty();
  }

  [Fact]
  public void TakeNoTapWhileTheMarblesAreMoving()
  {
    var cut = Watched();

    for (var i = 0; i < 80 && cut.FindAll("[data-testid^=timeline-why-]").Count == 0; i++)
    {
      cut.WaitForState(() => Clock.Waiting || cut.FindAll(Next).Count > 0, TimeSpan.FromSeconds(10));
      if (cut.FindAll(Next).Count > 0)
        cut.Find(Next).Click();
      else
        cut.InvokeAsync(() => Clock.Advance(TimeSpan.FromSeconds(10)));
    }

    cut.FindAll("[data-testid^=timeline-why-]").Should().OnlyContain(b => b.HasAttribute("disabled"));
  }

  private static int FrameOf(IRenderedComponent<GameTimeline> cut) =>
    int.Parse(cut.Find("[data-testid=game-timeline]").GetAttribute("data-frame")!, System.Globalization.CultureInfo.InvariantCulture);

  [Fact]
  public void SkipTheRecap()
  {
    var cut = Shown(shorter: true);

    cut.WaitForElement("[data-testid=timeline-skip]").Click();

    _done.Should().Be(1);
  }

  [Fact]
  public void SpeakSpanish()
  {
    var cut = Shown(shorter: false, words: Words.Spanish);

    TextOf(cut.Find("[data-testid=timeline-watch]")).Should().Be(Words.Spanish.FirstGame.Timeline.Watch);
  }
}
