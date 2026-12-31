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
/// time, and on to a real table. The clock is the test's, so the whole lesson plays in a moment.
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
    return cut.FindAll(Tap).Single();
  }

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

    var ace = NextTap(cut);

    ace.GetAttribute("data-testid").Should().Be($"card-{FirstGameScript.FirstTrick.Cards[2]}");
    TextOf(cut.Find(".question")).Should().Be("Can you beat the Queen of ♦\ufe0e? Tap your Ace of ♦\ufe0e.");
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

  [Theory]
  [InlineData("en")]
  [InlineData("es")]
  public void PlayToTheEndOneTapAtATime(string language)
  {
    Session.Name = "Ann";
    var cut = Opened(language == "es" ? Words.Spanish : Words.English);
    var asked = new List<FirstGameTap>();
    WinTheFirstTrick(cut);

    while (cut.FindAll("[data-testid=learn-end]").Count == 0)
    {
      NextTap(cut);   // Single: there is one glowing control
      if (StepOf(cut) is { } at)
      {
        var step = FirstGameScript.Steps[int.Parse(at, System.Globalization.CultureInfo.InvariantCulture)];
        asked.Add(step.Tap!.Value);
        OnlyTheTapIsOn(cut, step);
        PointsAtWhatIsThere(cut, step);
      }
      if (cut.FindAll("[data-testid=learn-end]").Count == 0)
        TapNext(cut);
      RunUntil(cut, () => cut.FindAll(Tap).Count > 0);
    }

    asked.Where((tap, i) => tap != FirstGameTap.Timeline || asked[i - 1] != tap).Should().Equal(FirstGameScript.Steps.Where(s => s.Tap is not null and not FirstGameTap.End).Select(s => s.Tap!.Value));
    TextOf(cut.Find("[data-testid=learn-final]")).Should().Contain("21").And.Contain("−4");
    var words = language == "es" ? Words.Spanish : Words.English;
    cut.FindAll("[data-testid=learned] .word").Select(TextOf).Should().Equal(words.FirstGame.Learned);
    cut.FindAll("[data-testid=learned] .means").Select(TextOf).Should().Equal(words.FirstGame.Means);
    Api.Usage.Select(u => u.Event).Should().Contain("LearnStarted").And.Contain("LearnFinished");
  }

  /// <summary>Of the cards, bids and suits on screen, only the step's own answers a tap; SKIP is the one other button, and in the recap a winning card may be asked why.</summary>
  private static void OnlyTheTapIsOn(IRenderedComponent<Learn> cut, FirstGameStep step)
  {
    var on = cut.FindAll("button:not([disabled])").Where(b => b.GetAttribute("aria-disabled") != "true").Select(b => b.GetAttribute("data-testid"))
      .Except(["learn-skip", "timeline-skip"]).Where(id => id?.StartsWith("timeline-why-", StringComparison.Ordinal) != true).ToList();
    on.Should().HaveCount(1, "one thing to tap at {0}: {1}", step.Tap, string.Join(", ", on));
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
    TextOf(cut.Find("[data-testid=learn-recap]")).Should().Contain("REMEMBER").And.Contain("A team that is set loses what it bid.");
  }

  [Fact]
  public void ReplayTheFirstHandAfterItsScore()
  {
    var cut = AtTheTable();
    PlayUntil(cut, () => cut.FindAll("[data-testid=learn-score]").Count > 0);
    cut.FindAll("[data-testid=learn-recap]").Should().BeEmpty("the marbles are this hand's recap");

    cut.Find("[data-testid=learn-next]").Click();
    cut.WaitForElement("[data-testid=game-timeline]");
    cut.WaitForElement("[data-testid=timeline-skip]").Click();

    cut.WaitForElement("[data-testid=learn-deal]");
    TextOf(cut.Find("[data-testid=hand-of]")).Should().Be("HAND 2 OF 4");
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
    Navigation.Uri.Should().NotContain("learn=true");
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
