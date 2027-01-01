using AngleSharp.Dom;
using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.PlayWithBots;
using Hoss.Ui;
using Hoss.Ui.Components;
using Hoss.Ui.FirstGame;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests.FirstGame;

/// <summary>
/// The first game's page (the TapAndSee flag): one trick, the name after it, four scripted hands with one glowing control at a
/// time (a few where the learner chooses), and on to a real table. The clock is the test's, so the whole lesson plays in a moment.
/// </summary>
public sealed class LearnShould : UiTest
{
  private const string Tap = "button[data-coach=focus]:not([disabled])";
  private const string GoOn = "[data-testid=learn-go-on]";

  public LearnShould() => Flags.Set(new Dictionary<string, bool> { [HossFeatures.TapAndSee] = true });

  private IRenderedComponent<Learn> Opened(Words? words = null) =>
    Render<Learn>(p => p.AddCascadingValue(words ?? Words.English));

  /// <summary>Lets the clock run until <paramref name="there"/>: every wait of the page is a timer of the test's clock.</summary>
  private void RunUntil(IRenderedComponent<Learn> cut, Func<bool> there)
  {
    for (var i = 0; i < 300; i++)
    {
      cut.WaitForState(() => there() || Clock.Waiting, TimeSpan.FromSeconds(10));
      if (there())
        return;
      cut.InvokeAsync(() => Clock.Advance(TimeSpan.FromSeconds(12)));
    }
    throw new InvalidOperationException("The first game never got there.");
  }

  private IElement NextTap(IRenderedComponent<Learn> cut)
  {
    RunUntil(cut, () => cut.FindAll(Tap).Count > 0);
    return _choose(cut.FindAll(Tap));
  }

  /// <summary>Which of the glowing things to tap: there is one, but where the learner chooses.</summary>
  private Func<IReadOnlyList<IElement>, IElement> _choose = open => open[0];

  /// <summary>Taps the one glowing thing, then waits for the page to answer it.</summary>
  private void TapNext(IRenderedComponent<Learn> cut)
  {
    var tap = NextTap(cut);
    var step = StepOf(cut);
    tap.Click();
    cut.WaitForState(() => cut.FindAll(Tap).Count == 0 || StepOf(cut) != step, TimeSpan.FromSeconds(10));
  }

  private static string? StepOf(IRenderedComponent<Learn> cut) => cut.Find("[data-testid=learn]").GetAttribute("data-step");

  private void WinTheFirstTrick(IRenderedComponent<Learn> cut)
  {
    TapNext(cut);
    RunUntil(cut, () => cut.FindAll(GoOn).Count > 0);
    cut.Find(GoOn).Click();
    RunUntil(cut, () => cut.FindAll("[data-testid=learn-name]").Count > 0 || cut.Find("[data-testid=learn]").GetAttribute("data-scene") == "Table");
  }

  private IRenderedComponent<Learn> AtTheTable()
  {
    Session.Name = "Ann";
    var cut = Opened();
    WinTheFirstTrick(cut);
    return cut;
  }

  /// <summary>Taps on until <paramref name="there"/>.</summary>
  private void PlayUntil(IRenderedComponent<Learn> cut, Func<bool> there)
  {
    for (var i = 0; i < 120; i++)
    {
      RunUntil(cut, () => there() || cut.FindAll(Tap).Count > 0);
      if (there())
        return;
      TapNext(cut);
    }
    throw new InvalidOperationException("The first game never got there.");
  }

  [Fact]
  public void GoToTheLandingPageWithTheFlagOff()
  {
    Flags.Set(new Dictionary<string, bool>());
    Navigation.NavigateTo("/learn");

    Opened().FindAll("[data-testid=learn]").Should().BeEmpty();

    Navigation.Uri.Should().Be("http://localhost/");
  }

  [Fact]
  public void FinishALessonUnderWayWhenTheFlagGoesOff()
  {
    var cut = Opened();

    cut.InvokeAsync(() => Flags.Set(new Dictionary<string, bool>()));

    WinTheFirstTrick(cut);
    cut.FindAll("[data-testid=learn-name]").Should().HaveCount(1);
  }

  [Fact]
  public void OpenOnACardToPlayAndNothingElse()
  {
    var cut = Opened();

    NextTap(cut);

    cut.FindAll(Tap).Select(c => c.GetAttribute("data-testid")).Should().BeEquivalentTo(["card-AD", "card-KD"], "either beats the queen");
    TextOf(cut.Find(".question")).Should().Be("Which card beats the Queen of ♦\ufe0e? Tap one.");
    cut.FindAll("[data-testid=first-trick] .playing-card").Should().HaveCount(2, "the two before you have played");
    cut.FindAll("[data-testid=learn-name], [data-testid=table]").Should().BeEmpty();
    Api.Requests.Should().NotContain(r => r.PathAndQuery != "/api/usage", "nothing asks the server");
  }

  [Fact]
  public void AskForTheNameAfterTheFirstWinAndRememberIt()
  {
    var cut = Opened();

    WinTheFirstTrick(cut);

    TextOf(cut.Find("[data-testid=learn-name]")).Should().Contain("ONE WIN ALREADY").And.Contain("What’s your name?");
    cut.Find("[data-testid=learn-name-done]").HasAttribute("disabled").Should().BeTrue("there is no name yet");
    cut.Find("[data-testid=learn-name-field]").Input("  Ann ");
    cut.Find("[data-testid=learn-name]").Submit();

    cut.WaitForElement("[data-testid=table]");
    Session.Name.Should().Be("Ann");
    JSInterop.Invocations["localStorage.setItem"].Should().Contain(i => Equals(i.Arguments[0], PlayerMemory.NameKey) && Equals(i.Arguments[1], "Ann"));
  }

  [Fact]
  public void SkipTheNameWhenTheDeviceKnowsIt()
  {
    JSInterop.Setup<string?>("localStorage.getItem", PlayerMemory.NameKey).SetResult("Ann");
    var cut = Opened();

    WinTheFirstTrick(cut);

    cut.FindAll("[data-testid=table]").Should().HaveCount(1);
    Session.Name.Should().Be("Ann");
  }

  [Fact]
  public void LeaveForTheLandingPageWithIKnowHow()
  {
    var cut = Opened();

    cut.Find("[data-testid=i-know-how]").Click();

    Navigation.Uri.Should().Be("http://localhost/");
    Services.GetRequiredService<FirstVisit>().KnowsHow.Should().BeTrue("the landing doesn't send them back");
  }

  /// <summary>With the first and with the last of the things to choose from: every answer leads on to the same end.</summary>
  [Theory]
  [InlineData("en", false)]
  [InlineData("es", true)]
  [InlineData("en", true)]
  public void PlayToTheEndOneTapAtATime(string language, bool last)
  {
    if (last)
      _choose = open => open[^1];
    Session.Name = "Ann";
    var cut = Opened(language == "es" ? Words.Spanish : Words.English);
    var asked = new List<string>();
    var chose = 0;
    WinTheFirstTrick(cut);

    while (cut.FindAll("[data-testid=learn-end]").Count == 0)
    {
      NextTap(cut);
      if (StepOf(cut) is { } at && (asked.Count == 0 || asked[^1] != at))
      {
        var step = StepAt(at);
        asked.Add(at);
        chose += step.Choices.Count > 0 ? 1 : 0;
        OnlyTheTapIsOn(cut, step);
        PointsAtWhatIsThere(cut, step);
      }
      if (cut.FindAll("[data-testid=learn-end]").Count == 0)
        TapNext(cut);
      RunUntil(cut, () => cut.FindAll(Tap).Count > 0);
    }

    chose.Should().Be(2, "and once on the first screen");
    asked.Where(at => !at.Contains('.')).Should().Equal(FirstGameScript.Steps.Select((s, i) => (s, i)).Where(s => s.s.Tap is not null and not FirstGameTap.End)
      .Select(s => s.i.ToString(System.Globalization.CultureInfo.InvariantCulture)), "a choice leaves the hand and comes back to it");
    TextOf(cut.Find("[data-testid=learn-final]")).Should().Contain("21").And.Contain("−4");
    var words = language == "es" ? Words.Spanish : Words.English;
    cut.FindAll("[data-testid=learned] .word").Select(TextOf).Should().Equal(words.FirstGame.Learned);
    cut.FindAll("[data-testid=learned] .means").Select(TextOf).Should().Equal(words.FirstGame.Means);
    Api.Usage.Select(u => u.Event).Should().Contain("LearnStarted").And.Contain("LearnFinished");
  }

  /// <summary>Of the cards, bids and suits on screen, only the step's own answers a tap; the only other buttons are SKIP and BACK.</summary>
  private static void OnlyTheTapIsOn(IRenderedComponent<Learn> cut, FirstGameStep step)
  {
    if (step.Choices.Count > 0)
    {
      cut.FindAll(Tap).Should().HaveCount(step.Choices.Count, "all that may be chosen glows, and nothing else");
      return;
    }
    var on = cut.FindAll("button:not([disabled])").Where(b => b.GetAttribute("aria-disabled") != "true").Select(b => b.GetAttribute("data-testid"))
      .Except(["learn-skip", "learn-back"]).ToList();
    on.Should().HaveCount(1, "one thing to tap at {0}: {1}", step.Tap, string.Join(", ", on));
  }

  /// <summary>The step on the page by its name: "54", or "54.1.0" for the first of the second answer's own.</summary>
  private static FirstGameStep StepAt(string at)
  {
    var parts = at.Split('.').Select(p => int.Parse(p, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
    var step = FirstGameScript.Steps[parts[0]];
    return parts.Length == 1 ? step : step.Choices[parts[1]].Aside[parts[2]];
  }

  /// <summary>Each thing the words are about is on the page for the finger and the glow to find.</summary>
  private static void PointsAtWhatIsThere(IRenderedComponent<Learn> cut, FirstGameStep step)
  {
    var looks = LooksOf(cut);
    looks.Should().HaveCount(step.Look.Count);
    foreach (var (look, on) in looks.Zip(step.Look))
      cut.FindAll(look).Should().HaveCount(on.Spot switch
      {
        FirstGameSpot.Tricks => on.At,
        FirstGameSpot.Hand => cut.FindAll("[data-testid=hand] .playing-card").Count,
        FirstGameSpot.Rungs => 6,
        _ => 1,
      }, "{0} is what the words are about", look);
  }

  private static IReadOnlyList<string> LooksOf(IRenderedComponent<Learn> cut) =>
    cut.Find("[data-testid=learn-pointing]").GetAttribute("data-looks")!.Split('|', StringSplitOptions.RemoveEmptyEntries);

  private static string Said(IRenderedComponent<Learn> cut) => TextOf(cut.Find("[data-testid=learn-words] .line"));

  [Fact]
  public void WaitForNextUnderWords()
  {
    var cut = AtTheTable();
    NextTap(cut).GetAttribute("data-testid").Should().Be("learn-go-on");
    var said = Said(cut);

    cut.InvokeAsync(() => Clock.Advance(TimeSpan.FromMinutes(5)));

    Said(cut).Should().Be(said, "words never move on alone");
    cut.Find(GoOn).Click();
    Said(cut).Should().NotBe(said);
    cut.FindAll(GoOn).Should().BeEmpty("a second tap on its way skips no line");
  }

  [Fact]
  public void KeepTheTrickOnTheTableUntilNext()
  {
    var cut = AtTheTable();
    PlayUntil(cut, () => cut.FindAll(GoOn).Count > 0 && LooksOf(cut) is ["[data-testid=card-AC]"]);

    cut.FindAll(".felt [data-place] .playing-card").Should().HaveCount(4);
    TextOf(cut.Find(".felt")).Should().Contain("WON").And.NotContain("WINNING");
    cut.FindAll("[data-testid=trick-collect]").Should().BeEmpty();

    cut.Find(GoOn).Click();

    cut.WaitForElement("[data-testid=trick-collect]").GetAttribute("style").Should().Contain("--collect-delay: 0ms", "it was looked at already");
  }

  [Fact]
  public void DrawTheWordsAsTheThingsTheyMean()
  {
    var cut = AtTheTable();
    PlayUntil(cut, () => cut.FindAll("[data-testid=hand] [data-coach=focus][data-testid=card-QS]").Count > 0);

    var words = cut.Find("[data-testid=learn-words]");
    var card = words.QuerySelector("[data-testid=mini-card]")!;
    (card.GetAttribute("data-card"), card.GetAttribute("aria-label"), card.HasAttribute("data-from")).Should().Be(("QS", "Queen of spades", true));
    TextOf(card).Should().Be("Queen of ♠\ufe0e", "a new player may not know what Q♠ is");
    words.QuerySelector(".disc")!.GetAttribute("aria-hidden").Should().Be("true", "its name follows");

    PlayUntil(cut, () => cut.FindAll("[data-testid=learn-words] .red-suit-words").Count > 0);
    cut.Find("[data-testid=learn-words] .red-suit-words").TextContent.Should().Be("hearts");
  }

  [Fact]
  public void NameACardWithItsSignInSpanishToo() =>
    Hoss.Ui.Table.CardText.NameWithSign(Card.Parse("AD"), Words.Spanish.Table).Should().Be("As de ♦\ufe0e");

  [Fact]
  public void ShowBothRedJacksOnTopOfTheBossSuit()
  {
    Session.Name = "Ann";
    Navigation.NavigateTo("/learn?hand=4");
    var cut = Opened();

    PlayUntil(cut, () => cut.FindAll("[data-testid=coach-ladder]").Count > 0);

    cut.FindAll("[data-testid=coach-ladder] .rung .playing-card").Take(2).Select(c => c.GetAttribute("data-testid")).Should().Equal("card-JH", "card-JD");
    TapNext(cut);
    cut.FindAll("[data-testid=coach-ladder]").Should().BeEmpty();
  }

  [Fact]
  public void NotAnswerATapOnAnotherCard()
  {
    var cut = AtTheTable();
    PlayUntil(cut, () => cut.FindAll("[data-testid=hand] button[data-coach=focus]").Count > 0);
    var step = StepOf(cut);

    foreach (var card in cut.FindAll("[data-testid=hand] button.playing-card:not([data-coach])").Select(c => c.GetAttribute("data-testid")).ToList())
      cut.Find($"[data-testid=hand] [data-testid={card}]").Click();

    StepOf(cut).Should().Be(step);
  }

  [Fact]
  public void KeepTheFirstHandsPromiseAndTrumpToItself()
  {
    var cut = AtTheTable();

    cut.Find("[data-testid=table]").GetAttribute("data-hide-bid").Should().Be("true");
    cut.FindAll("[data-testid=trump-mark], [data-testid=won-bid]").Should().BeEmpty();

    PlayUntil(cut, () => cut.FindAll("[data-testid=learn-score]").Count > 0);
    cut.Find("[data-testid=table]").HasAttribute("data-hide-bid").Should().BeFalse();
    TextOf(cut.Find("[data-testid=learn-points]")).Should().Be("+4");
  }

  [Fact]
  public void ShowTheHandsTitleWhileItsCardsAreDealt()
  {
    Session.Name = "Ann";
    Navigation.NavigateTo("/learn?hand=3");
    var cut = Opened();

    TextOf(cut.WaitForElement("[data-testid=hand-title]")).Should().Contain("HAND 3 OF 4").And.Contain("Break their promise");
    TextOf(cut.Find("[data-testid=learn-words] [role=status]")).Should().Be("Break their promise", "a screen reader hears it with the words");
    cut.FindAll(Tap).Should().BeEmpty("it goes by itself");

    NextTap(cut);
    cut.FindAll("[data-testid=hand-title], [data-testid=hand-title-heard]").Should().BeEmpty();
  }

  [Fact]
  public void SayWhoseTheBrokenPromiseWas()
  {
    Services.GetRequiredService<GameSession>().Name = "Ann";
    Navigation.NavigateTo("/learn?hand=3");
    var cut = Opened();

    PlayUntil(cut, () => cut.FindAll("[data-testid=learn-score]").Count > 0);

    TextOf(cut.Find("[data-testid=learn-points]")).Should().Be("THEM −4");
    TextOf(cut.Find("[data-testid=learn-score]")).Should().Contain("YOU STOPPED THEM!");
    TextOf(cut.Find("[data-testid=learn-recap]")).Should().Contain("REMEMBER").And.Contain("Only the team that won the bid can score.");
  }

  [Fact]
  public void GoFromEachHandsScoreStraightToTheNextHand()
  {
    var cut = AtTheTable();
    PlayUntil(cut, () => cut.FindAll("[data-testid=learn-score]").Count > 0);
    TextOf(cut.Find("[data-testid=learn-recap]")).Should().Contain("The highest card wins, unless someone plays trump.");
    cut.Find("[data-testid=learn-next]").Click();
    cut.WaitForElement("[data-testid=learn-deal]");
    PlayUntil(cut, () => cut.FindAll("[data-testid=learn-score]").Count > 0);

    cut.Find("[data-testid=learn-next]").Click();

    cut.WaitForElement("[data-testid=hand-title]");
    TextOf(cut.Find("[data-testid=hand-of]")).Should().Be("HAND 3 OF 4");
  }

  private IRenderedComponent<Learn> AtHand(int hand)
  {
    Session.Name = "Ann";
    Navigation.NavigateTo($"/learn?hand={hand}");
    return Opened();
  }

  /// <summary>A new element plays its card's deal again, so once a hand's title is gone no card may still be marked as dealt.</summary>
  [Fact]
  public void DealTheCardsOnce()
  {
    var cut = AtHand(2);
    var dealt = 0;

    while (cut.FindAll("[data-testid=learn-end]").Count == 0)
    {
      RunUntil(cut, () => cut.FindAll($"[data-testid=hand-title], {Tap}").Count > 0);
      if (cut.FindAll("[data-testid=hand-title]").Count > 0)
      {
        cut.FindAll("[data-testid=hand] [data-motion=dealt]").Should().HaveCount(6);
        dealt++;
        RunUntil(cut, () => cut.FindAll("[data-testid=hand-title]").Count == 0);
      }
      NextTap(cut);
      cut.FindAll("[data-testid=hand] [data-motion=dealt]").Should().BeEmpty("the cards are in the hand already");
      if (cut.FindAll("[data-testid=learn-end]").Count == 0)
        TapNext(cut);
    }

    dealt.Should().Be(3);
  }

  [Fact]
  public void ShowTheOrderOfTheCardsAfterTheFirstWin()
  {
    var cut = AtTheTable();
    NextTap(cut);

    cut.Find("[data-testid=coach-ladder]").GetAttribute("data-part").Should().Be("Ranks");
    cut.FindAll("[data-testid=coach-ladder] .playing-card").Select(c => c.GetAttribute("data-testid")).Should()
      .Equal("card-AD", "card-KD", "card-QD", "card-JD", "card-10D", "card-9D");
    Said(cut).Should().Be("From high to low: ace, king, queen, jack, 10, 9.");
  }

  [Fact]
  public void WinWithTheKingTooAndKeepTheAceForLater()
  {
    Session.Name = "Ann";
    var cut = Opened();
    NextTap(cut);

    cut.Find("[data-testid=hand] [data-testid=card-KD]").Click();
    RunUntil(cut, () => cut.FindAll(GoOn).Count > 0);

    TextOf(cut.Find(".question [role=status]")).Should().Be("Your King of ♦\ufe0e is highest, so you win all four cards!");
    TextOf(cut.Find("[data-testid=first-trick] [data-testid=card-KD]").ParentElement!).Should().Contain("WON");
    cut.Find(GoOn).Click();
    PlayUntil(cut, () => cut.FindAll($"[data-testid=hand] {Tap}[data-testid=card-AD]").Count > 0);
    Said(cut).Should().Be("You won, so you start again. Try your Ace of ♦\ufe0e.");
  }

  /// <summary>Each answer to "how many can your team win?": why 3 is a good one, and 3 is what the team promises.</summary>
  [Theory]
  [InlineData(Bid.Three, "so 3 is a good promise")]
  [InlineData(Bid.Five, "That’s brave!")]
  [InlineData(Bid.Hoss, "That’s brave!")]
  [InlineData(Bid.Pass, "You could, but")]
  public void LetTheLearnerPromiseFirstAndThenSayWhyThreeIsGood(Bid bid, string answer)
  {
    var cut = AtHand(2);
    PlayUntil(cut, () => cut.FindAll("[data-testid=bid-pad]").Count > 0);
    NextTap(cut);
    cut.FindAll($"[data-testid=bid-pad] {Tap}").Select(b => b.GetAttribute("data-testid")).Should()
      .Equal("bid-Pass", "bid-Three", "bid-Four", "bid-Five", "bid-Six", "bid-Hoss");
    cut.FindAll("[data-testid=hand] button[disabled]").Should().BeEmpty("the learner counts on these cards, so none is dimmed");

    cut.Find($"[data-testid=bid-{bid}]").Click();

    NextTap(cut);
    Said(cut).Should().Contain(answer);
    TapNext(cut);
    NextTap(cut);
    Said(cut).Should().StartWith("Yours is highest");
    TextOf(cut.Find("[data-testid=bid-bottom]")).Should().Contain("3");
  }

  [Fact]
  public void LetTheWeakerCardBeTakenBack()
  {
    var cut = AtHand(3);
    PlayUntil(cut, () => cut.FindAll($"[data-testid=hand] {Tap}").Count == 2);
    cut.FindAll($"[data-testid=hand] {Tap}").Select(c => c.GetAttribute("data-testid")).Should().BeEquivalentTo(["card-AD", "card-QD"]);

    cut.Find("[data-testid=hand] [data-testid=card-QD]").Click();

    NextTap(cut).GetAttribute("data-testid").Should().Be("learn-take-back");
    Said(cut).Should().StartWith("The King of ♦\ufe0e is higher");
    cut.FindAll(".felt [data-place] .playing-card").Should().HaveCount(4, "the trick is seen to go to them");
    cut.FindAll("[data-testid=trick-collect]").Should().BeEmpty("but nothing is lost");

    TapNext(cut);

    NextTap(cut).GetAttribute("data-testid").Should().Be("card-AD");
    cut.FindAll("[data-testid=hand] .playing-card").Should().HaveCount(5, "the queen is back");
    cut.FindAll(".felt [data-place] .playing-card").Should().HaveCount(1);
    TapNext(cut);
    NextTap(cut);
    Said(cut).Should().StartWith("That’s 1 for you");
  }

  private const string Back = "[data-testid=learn-back]";

  /// <summary>What the learner sees at a step: where the lesson is, its words (a hand's score hides them), the cards in the hand and on the felt, and what glows.</summary>
  private static string Shown(IRenderedComponent<Learn> cut) => string.Join(" | ",
    StepOf(cut), string.Join(' ', cut.FindAll(".learn:not(:has([data-testid=learn-score])) [data-testid=learn-words] .line").Select(TextOf)), TextOf(cut.Find("[data-testid=hand-of]")),
    string.Join(' ', cut.FindAll("[data-testid=hand] .playing-card").Select(c => c.GetAttribute("data-testid"))),
    string.Join(' ', cut.FindAll(".felt [data-place] .playing-card").Select(c => c.GetAttribute("data-testid"))),
    string.Join(' ', cut.FindAll("[data-testid=trump-mark], [data-testid=won-bid], [data-testid=learn-score]").Select(TextOf)),
    string.Join(' ', cut.FindAll(Tap).Select(t => t.GetAttribute("data-testid"))));

  /// <summary>Every step of the lesson and back again: each is as it was, nothing flies, and the way forward is open from the first.</summary>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void GoBackThroughEveryStepAsItWas(bool last)
  {
    if (last)
      _choose = open => open[^1];
    var cut = AtTheTable();
    NextTap(cut);
    cut.FindAll(Back).Should().BeEmpty("there is nothing before the table's first words");
    var seen = new Stack<string>();
    while (cut.FindAll("[data-testid=learn-end]").Count == 0)
    {
      seen.Push(Shown(cut));
      TapNext(cut);
      NextTap(cut);
    }

    while (seen.TryPop(out var before))
    {
      cut.Find(Back).Click();
      NextTap(cut);
      Shown(cut).Should().Be(before);
      cut.FindAll("[data-testid=trick-collect], [data-arrive-from], [data-motion=dealt]").Should().BeEmpty("nothing moves on the way back, at {0}", before);
    }

    cut.FindAll(Back).Should().BeEmpty();
    PlayUntil(cut, () => cut.FindAll("[data-testid=learn-end]").Count > 0);
    Api.Usage.Count(u => u.Event == "LearnFinished").Should().Be(1, "the lesson is finished once, however often its end is seen");
  }

  [Fact]
  public void LetTheLearnerChangeTheirBidByGoingBack()
  {
    var cut = AtHand(2);
    PlayUntil(cut, () => cut.FindAll("[data-testid=bid-pad]").Count > 0);
    NextTap(cut);
    cut.Find("[data-testid=bid-Pass]").Click();
    NextTap(cut);
    Said(cut).Should().Contain("You could, but");

    cut.Find(Back).Click();

    NextTap(cut);
    cut.FindAll($"[data-testid=bid-pad] {Tap}").Should().HaveCount(6, "every bid is open again");
    cut.Find("[data-testid=bid-Three]").Click();
    NextTap(cut);
    Said(cut).Should().Contain("so 3 is a good promise");
  }

  /// <summary>A tap too soon: BACK needn't wait for the cards it set off, and they don't go on behind it.</summary>
  [Fact]
  public void TakeATapBackWhileItsCardsStillMove()
  {
    var cut = AtTheTable();
    PlayUntil(cut, () => cut.FindAll($"[data-testid=hand] {Tap}[data-testid=card-9C]").Count > 0);
    var before = Shown(cut);
    TapNext(cut);
    cut.FindAll(Tap).Should().BeEmpty("the others play");

    cut.Find(Back).Click();
    NextTap(cut);
    cut.InvokeAsync(() => Clock.Advance(TimeSpan.FromMinutes(1)));

    Shown(cut).Should().Be(before);
  }

  [Theory]
  [InlineData("en", "BACK")]
  [InlineData("es", "ATRÁS")]
  public void NameTheWayBack(string language, string name)
  {
    Session.Name = "Ann";
    Navigation.NavigateTo("/learn?hand=4");
    var cut = Opened(language == "es" ? Words.Spanish : Words.English);
    TapNext(cut);

    TextOf(cut.Find(Back)).Should().EndWith(name);
    cut.Find($"{Back} [aria-hidden=true]").TextContent.Should().Be("‹", "a screen reader hears the word alone");
  }

  /// <summary>The real table asks for a second tap: the last screen names both buttons as they are written there.</summary>
  [Theory]
  [InlineData("en")]
  [InlineData("es")]
  public void NameTheRealTablesButtons(string language)
  {
    var words = language == "es" ? Words.Spanish : Words.English;
    words.FirstGame.NextARealOne.Should().Contain(words.Table.Play).And.Contain(words.Table.Confirm).And.Contain("31");
  }

  [Fact]
  public void OpenAtAHandForTryingItOut()
  {
    Navigation.NavigateTo("/learn?hand=4");

    var cut = Opened();

    TextOf(cut.WaitForElement("[data-testid=hand-of]")).Should().Be("HAND 4 OF 4");
  }

  [Fact]
  public void LeaveWithSkip()
  {
    var cut = AtTheTable();

    cut.Find("[data-testid=learn-skip]").Click();

    Navigation.Uri.Should().Be("http://localhost/");
    Api.Usage.Select(u => u.Event).Should().Contain("LearnSkipped");
  }

  private IRenderedComponent<Learn> AtTheEnd()
  {
    Session.Name = "Ann";
    Navigation.NavigateTo("/learn?hand=4");
    var cut = Opened();
    PlayUntil(cut, () => cut.FindAll("[data-testid=learn-end]").Count > 0);
    return cut;
  }

  [Fact]
  public void GoOnToARealTableOfEasyBotsWithGuidedOn()
  {
    Api.Reply(HttpMethod.Post, PlayWithBots.Route, new { gameId = 777002, playerId = 1, team = "NorthSouth", seat = 0, seatToken = "token" });
    Api.Game = Game(777002, Player(1, "Ann", 0));
    var cut = AtTheEnd();

    cut.Find("[data-testid=play-a-real-one]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().Contain("/games/777002/play"));
    Navigation.Uri.Should().NotContain("learn=true").And.Contain("first=true", "its first hands help with the bid");
    Settings.Guided.Should().BeTrue("the cards that can't be played stay gray, as in the lesson");
  }

  [Fact]
  public void GoHomeWithNotNow()
  {
    var cut = AtTheEnd();

    cut.Find("[data-testid=learn-home]").Click();

    Navigation.Uri.Should().Be("http://localhost/");
  }
}
