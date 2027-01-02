using AngleSharp.Dom;
using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Features.PlayWithBots;
using Hoss.Ui;
using Hoss.Ui.Components;
using Hoss.Ui.FirstGame;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.FirstGame;

/// <summary>
/// The first game's page (the TapAndSee flag): one trick, the name after it, the path of five missions, each at the table with one
/// glowing control at a time (a few where the learner chooses) and with its reward, and on to a real table. The clock is the test's, so the whole lesson plays in a moment.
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
    var place = PlaceOf(cut);
    tap.Click();
    cut.WaitForState(() => cut.FindAll(Tap).Count == 0 || PlaceOf(cut) != place, TimeSpan.FromSeconds(10));
  }

  private static string? StepOf(IRenderedComponent<Learn> cut) => cut.Find("[data-testid=learn]").GetAttribute("data-step");

  private static string SceneOf(IRenderedComponent<Learn> cut) => cut.Find("[data-testid=learn]").GetAttribute("data-scene")!;

  private static string PlaceOf(IRenderedComponent<Learn> cut) => $"{SceneOf(cut)} {cut.Find("[data-testid=learn]").GetAttribute("data-mission")} {StepOf(cut)} {cut.FindAll("[data-testid=learn-end]").Count}";

  private void WinTheFirstTrick(IRenderedComponent<Learn> cut)
  {
    TapNext(cut);
    RunUntil(cut, () => cut.FindAll(GoOn).Count > 0);
    cut.Find(GoOn).Click();
    RunUntil(cut, () => SceneOf(cut) is "Name" or "Path");
  }

  private IRenderedComponent<Learn> AtTheTable()
  {
    Session.Name = "Ann";
    var cut = Opened();
    WinTheFirstTrick(cut);
    cut.Find("[data-testid=mission-1]").Click();
    return cut;
  }

  /// <summary>A mission at the table, as /learn?mission=N opens it.</summary>
  private IRenderedComponent<Learn> AtMission(int mission, Words? words = null)
  {
    Session.Name = "Ann";
    Navigation.NavigateTo($"/learn?mission={mission}");
    return Opened(words);
  }

  /// <summary>What the device keeps of the lesson, as the page last wrote it.</summary>
  private LessonPlace Kept() => System.Text.Json.JsonSerializer.Deserialize<LessonPlace>(
    (string)JSInterop.Invocations["localStorage.setItem"].Last(i => Equals(i.Arguments[0], LessonMemory.StorageKey)).Arguments[1]!, System.Text.Json.JsonSerializerOptions.Web)!;

  private void Keep(LessonPlace place) =>
    JSInterop.Setup<string?>("localStorage.getItem", LessonMemory.StorageKey).SetResult(System.Text.Json.JsonSerializer.Serialize(place, System.Text.Json.JsonSerializerOptions.Web));

  /// <summary>The path, as someone finds it who comes back with <paramref name="place"/> on their device.</summary>
  private IRenderedComponent<Learn> BackAt(LessonPlace place)
  {
    Session.Name = "Ann";
    Keep(place);
    Navigation.NavigateTo("/learn");
    return Opened();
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

    cut.WaitForElement("[data-testid=mission-path]");
    Session.Name.Should().Be("Ann");
    JSInterop.Invocations["localStorage.setItem"].Should().Contain(i => Equals(i.Arguments[0], PlayerMemory.NameKey) && Equals(i.Arguments[1], "Ann"));
  }

  [Fact]
  public void SkipTheNameWhenTheDeviceKnowsIt()
  {
    JSInterop.Setup<string?>("localStorage.getItem", PlayerMemory.NameKey).SetResult("Ann");
    var cut = Opened();

    WinTheFirstTrick(cut);

    SceneOf(cut).Should().Be("Path");
    Session.Name.Should().Be("Ann");
    Kept().Back.Should().BeFalse("they were no new player");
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
    var words = language == "es" ? Words.Spanish : Words.English;
    var cut = Opened(words);
    var chose = 0;
    WinTheFirstTrick(cut);
    foreach (var mission in FirstGameScript.Missions)
    {
      var asked = new List<string>();
      NextTap(cut).GetAttribute("data-testid").Should().Be($"mission-{mission.Number}", "the next one glows");
      TapNext(cut);
      while (true)
      {
        NextTap(cut);
        if (SceneOf(cut) == "Reward")
          break;
        var step = mission.StepAt(StopAt(StepOf(cut)!))!;
        asked.Add(StepOf(cut)!);
        chose += step.Choices.Count > 0 ? 1 : 0;
        OnlyTheTapIsOn(cut, step);
        PointsAtWhatIsThere(cut, step);
        TapNext(cut);
      }
      asked.Where(at => !at.Contains('.')).Should().Equal(mission.Steps.Select((s, i) => (s, i)).Where(s => s.s.Tap is not null)
        .Select(s => s.i.ToString(System.Globalization.CultureInfo.InvariantCulture)), "a choice leaves the hand and comes back to it");
      TextOf(cut.Find("[data-testid=reward-title]")).Should().Be(words.FirstGame.RewardTitles[mission.Number - 1]);
      Kept().Should().Match<LessonPlace>(p => p.Done == mission.Number && p.Open == null);
      TapNext(cut);
    }

    chose.Should().Be(2, "and once on the first screen");
    cut.WaitForElement("[data-testid=learn-end]");
    cut.FindAll("[data-testid=learned] .word").Select(TextOf).Should().Equal(words.FirstGame.Learned);
    cut.FindAll("[data-testid=learned] .means").Select(TextOf).Should().Equal(words.FirstGame.Means);
    Api.Usage.Select(u => u.Event).Where(e => e!.StartsWith("Learn", StringComparison.Ordinal)).Should().Equal("LearnStarted", "LearnFinished");
  }

  /// <summary>Of the cards, bids and suits on screen, only the step's own answers a tap; the only other buttons are the cross and BACK.</summary>
  private static void OnlyTheTapIsOn(IRenderedComponent<Learn> cut, FirstGameStep step)
  {
    if (step.Choices.Count > 0)
    {
      cut.FindAll(Tap).Should().HaveCount(step.Choices.Count, "all that may be chosen glows, and nothing else");
      return;
    }
    var on = cut.FindAll("button:not([disabled])").Where(b => b.GetAttribute("aria-disabled") != "true").Select(b => b.GetAttribute("data-testid"))
      .Except(["leave-mission", "learn-back"]).ToList();
    on.Should().HaveCount(1, "one thing to tap at {0}: {1}", step.Tap, string.Join(", ", on));
  }

  /// <summary>The step on the page by its name: "54", or "54.1.0" for the first of the second answer's own.</summary>
  private static LessonStop StopAt(string at)
  {
    var parts = at.Split('.').Select(p => int.Parse(p, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
    return parts.Length == 1 ? new(parts[0]) : new(parts[0], parts[1], parts[2]);
  }

  /// <summary>Each thing the words are about is on the page for the finger and the glow to find.</summary>
  private static void PointsAtWhatIsThere(IRenderedComponent<Learn> cut, FirstGameStep step)
  {
    var looks = LooksOf(cut);
    looks.Should().HaveCount(step.Look.Count);
    foreach (var (look, on) in looks.Zip(step.Look))
      cut.FindAll(look).Should().HaveCount(on.Spot == FirstGameSpot.Tricks ? on.At : 1, "{0} is what the words are about", look);
  }

  private static IReadOnlyList<string> LooksOf(IRenderedComponent<Learn> cut) =>
    cut.Find("[data-testid=learn-pointing]").GetAttribute("data-looks")!.Split('|', StringSplitOptions.RemoveEmptyEntries);

  private static string Said(IRenderedComponent<Learn> cut) => TextOf(cut.Find("[data-testid=learn-words] .line"));

  [Fact]
  public void WaitForNextUnderWords()
  {
    var cut = AtMission(4);
    NextTap(cut).GetAttribute("data-testid").Should().Be("learn-go-on");
    var said = Said(cut);

    cut.InvokeAsync(() => Clock.Advance(TimeSpan.FromMinutes(5)));

    Said(cut).Should().Be(said, "words never move on alone");
    cut.Find(GoOn).Click();
    cut.FindAll(GoOn).Should().BeEmpty("a second tap on its way skips no line");
    NextTap(cut);
    Said(cut).Should().NotBe(said);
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

    cut = AtMission(2);
    PlayUntil(cut, () => cut.FindAll("[data-testid=learn-words] .red-suit-words").Count > 0);
    cut.Find("[data-testid=learn-words] .red-suit-words").TextContent.Should().Be("Hearts");
  }

  [Fact]
  public void NameACardWithItsSignInSpanishToo() =>
    Hoss.Ui.Table.CardText.NameWithSign(Card.Parse("AD"), Words.Spanish.Table).Should().Be("As de ♦\ufe0e");

  [Fact]
  public void ShowBothRedJacksOnTopOfTheBossSuit()
  {
    var cut = AtMission(5);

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

    cut = AtMission(2);
    PlayUntil(cut, () => cut.FindAll("[data-testid=trump-mark]").Count > 0);
    NextTap(cut);
    Said(cut).Should().Contain("TRUMP", "it shows as it gets its name");
  }

  /// <summary>A mission opens on its own table: no score from the hand before, no trick of it, and its name while the cards are dealt.</summary>
  [Fact]
  public void ShowTheMissionsNameWhileItsCardsAreDealt()
  {
    var cut = AtMission(3);

    cut.FindAll(".felt [data-place] .playing-card, [data-testid=trick-collect]").Should().BeEmpty();
    RunUntil(cut, () => cut.FindAll("[data-testid=hand-title]").Count > 0);
    TextOf(cut.Find("[data-testid=hand-title]")).Should().Contain("MISSION 3 OF 5").And.Contain("Make a promise");
    TextOf(cut.Find("[data-testid=learn-words] [role=status]")).Should().Be("Make a promise", "a screen reader hears it with the words");
    cut.FindAll(Tap).Should().BeEmpty("it goes by itself");

    NextTap(cut);
    cut.FindAll("[data-testid=hand-title], [data-testid=hand-title-heard]").Should().BeEmpty();
  }

  /// <summary>A new element plays its card's deal again, so once a hand's title is gone no card may still be marked as dealt.</summary>
  [Fact]
  public void DealTheCardsOnce()
  {
    var cut = AtMission(3);
    RunUntil(cut, () => cut.FindAll("[data-testid=hand-title]").Count > 0);
    cut.FindAll("[data-testid=hand] [data-motion=dealt]").Should().HaveCount(6);

    while (SceneOf(cut) == "Table")
    {
      NextTap(cut);
      cut.FindAll("[data-testid=hand] [data-motion=dealt]").Should().BeEmpty("the cards are in the hand already");
      TapNext(cut);
      RunUntil(cut, () => cut.FindAll(Tap).Count > 0);
    }
  }

  [Fact]
  public void ShowTheOrderOfTheCardsAfterTheFirstWin()
  {
    var cut = AtTheTable();
    NextTap(cut);

    cut.Find("[data-testid=coach-ladder]").GetAttribute("data-part").Should().Be("Ranks");
    cut.FindAll("[data-testid=coach-ladder] .playing-card").Select(c => c.GetAttribute("data-testid")).Should()
      .Equal("card-AD", "card-KD", "card-QD", "card-JD", "card-10D", "card-9D");
    Said(cut).Should().Be("Four cards are a TRICK. You won it, so you start the next: Nine of ♣\ufe0e.");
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
    Kept().KingFirst.Should().BeTrue();
    Said(cut).Should().Be("You won, so you start again. Try your Ace of ♦\ufe0e.");
  }

  /// <summary>The first mission's reward, and its sign on the road from then on, have the learner's own winning card in them.</summary>
  [Theory]
  [InlineData("KD", "wood", "country", "en")]
  [InlineData("KD", "neon", "vegas", "es")]
  [InlineData("KD", "neon", "vegas", "en")]
  [InlineData("KD", "wood", "country", "es")]
  [InlineData("AD", "wood", "country", "es")]
  [InlineData("AD", "neon", "vegas", "en")]
  public void ShowTheCardTheyWonWithInTheFirstReward(string card, string theme, string look, string language)
  {
    var words = language == "es" ? Words.Spanish : Words.English;
    Services.GetRequiredService<Hoss.Ui.Theme.ThemeService>().Select(theme);
    var drawing = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-missions.js");
    drawing.Mode = JSRuntimeMode.Loose;
    Session.Name = "Ann";
    var cut = Opened(words);
    NextTap(cut);

    cut.Find($"[data-testid=hand] [data-testid=card-{card}]").Click();
    PlayUntil(cut, () => SceneOf(cut) == "Reward");

    drawing.Invocations["playReward"].Single().Arguments.Skip(1).Should().Equal(look, 1, words.FirstGame.SetStamp, card);
    NextTap(cut).Click();
    cut.WaitForAssertion(() => WonOn(drawing.Invocations["drawRoad"].Last()).Should().Be(card));
  }

  /// <summary>Played again with the other card, the reward has that one; the road keeps the one they first won with.</summary>
  [Fact]
  public void ShowTheOtherCardWhenTheyPlayAgainWithIt()
  {
    var drawing = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-missions.js");
    drawing.Mode = JSRuntimeMode.Loose;
    var cut = BackAt(Done(1) with { KingFirst = true });
    WonOn(drawing.Invocations["drawRoad"].Single()).Should().Be("KD");

    cut.Find("[data-testid=mission-1]").Click();
    NextTap(cut);
    cut.Find("[data-testid=hand] [data-testid=card-AD]").Click();
    PlayUntil(cut, () => SceneOf(cut) == "Reward");

    drawing.Invocations["playReward"].Single().Arguments[4].Should().Be("AD");
    NextTap(cut).Click();
    cut.WaitForAssertion(() => drawing.Invocations["drawRoad"].Should().HaveCount(2));
    WonOn(drawing.Invocations["drawRoad"].Last()).Should().Be("KD");
  }

  /// <summary>The page is reloaded halfway through the first mission: the card they won with is in what the device keeps.</summary>
  [Fact]
  public void KeepTheWinningCardThroughAReload()
  {
    var drawing = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-missions.js");
    drawing.Mode = JSRuntimeMode.Loose;
    Session.Name = "Ann";
    var cut = Opened();
    NextTap(cut);
    cut.Find("[data-testid=hand] [data-testid=card-KD]").Click();
    PlayUntil(cut, () => SceneOf(cut) == "Table");
    TapNext(cut);
    NextTap(cut);
    var kept = Kept();
    kept.Should().Match<LessonPlace>(p => p.KingFirst && p.Done == 0 && p.Open != null);

    var again = BackAt(kept);
    PlayUntil(again, () => SceneOf(again) == "Reward");

    drawing.Invocations["playReward"].Single().Arguments[4].Should().Be("KD");
  }

  /// <summary>Another tab's place can take over, and with it the card that tab won with: the sign follows.</summary>
  [Fact]
  public void DrawTheSignAnewWhenItsCardChanges()
  {
    var drawing = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-missions.js");
    drawing.Mode = JSRuntimeMode.Loose;
    var path = Render<Hoss.Ui.Components.MissionPath>(p => p.Add(c => c.Look, "country").Add(c => c.Place, new LessonPlace { KingFirst = true }));
    WonOn(drawing.Invocations["drawRoad"].Single()).Should().Be("KD");

    path.Render(p => p.Add(c => c.Place, new LessonPlace()));

    path.WaitForAssertion(() => WonOn(drawing.Invocations["drawRoad"].Last()).Should().Be("AD"));
  }

  private static object? WonOn(JSRuntimeInvocation drawn) => drawn.Arguments[2]!.GetType().GetProperty("won")!.GetValue(drawn.Arguments[2]);

  /// <summary>Each answer to "how many can your team win?": why 3 is a good one, and 3 is what the team promises.</summary>
  [Theory]
  [InlineData(Bid.Three, "so 3 fits")]
  [InlineData(Bid.Five, "Brave!")]
  [InlineData(Bid.Hoss, "Brave!")]
  [InlineData(Bid.Pass, "so don’t pass")]
  public void LetTheLearnerPromiseFirstAndThenSayWhyThreeIsGood(Bid bid, string answer)
  {
    var cut = AtMission(3);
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
    Said(cut).Should().StartWith("You promised most");
    TextOf(cut.Find("[data-testid=race-flag]")).Should().Contain("3");
  }

  [Fact]
  public void LetTheWeakerCardBeTakenBack()
  {
    var cut = AtMission(4);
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

  /// <summary>What the learner sees at a step: how far the mission is, its words, the cards in the hand and on the felt, and what glows.</summary>
  private static string Shown(IRenderedComponent<Learn> cut) => string.Join(" | ",
    StepOf(cut), string.Join(' ', cut.FindAll("[data-testid=learn-words] .line").Select(TextOf)), cut.Find("[data-testid=mission-progress]").GetAttribute("aria-valuenow"),
    string.Join(' ', cut.FindAll("[data-testid=hand] .playing-card").Select(c => c.GetAttribute("data-testid"))),
    string.Join(' ', cut.FindAll(".felt [data-place] .playing-card").Select(c => c.GetAttribute("data-testid"))),
    string.Join(' ', cut.FindAll("[data-testid=trump-mark], [data-testid=won-bid]").Select(TextOf)),
    string.Join(' ', cut.FindAll(Tap).Select(t => t.GetAttribute("data-testid"))));

  /// <summary>Every step of a mission and back again: each is as it was, nothing flies, and its first step is as far as BACK goes.</summary>
  [Theory]
  [InlineData(1, false)]
  [InlineData(2, false)]
  [InlineData(3, false)]
  [InlineData(3, true)]
  [InlineData(4, true)]
  [InlineData(5, false)]
  public void GoBackThroughEveryStepAsItWas(int mission, bool last)
  {
    if (last)
      _choose = open => open[^1];
    var cut = AtMission(mission);
    NextTap(cut);
    cut.FindAll(Back).Should().BeEmpty("there is nothing before the mission's first words");
    var seen = new Stack<string>();
    while (true)
    {
      NextTap(cut);
      if (FirstGameScript.Missions[mission - 1].Steps.Skip(StopAt(StepOf(cut)!).At + 1).All(s => s.Tap is null))
        break;   // the next tap ends the mission
      if (cut.FindAll("[data-testid=learn-take-back]").Count == 0)
        seen.Push(Shown(cut));
      TapNext(cut);
    }

    while (seen.TryPop(out var before))
    {
      cut.InvokeAsync(() => Clock.Advance(TimeSpan.FromSeconds(1)));
      cut.Find(Back).Click();
      NextTap(cut);
      Shown(cut).Should().Be(before);
      cut.FindAll("[data-testid=trick-collect], [data-arrive-from], [data-motion=dealt]").Should().BeEmpty("nothing moves on the way back, at {0}", before);
    }

    cut.FindAll(Back).Should().BeEmpty();
    PlayUntil(cut, () => SceneOf(cut) == "Reward");
  }

  [Fact]
  public void LetTheLearnerChangeTheirBidByGoingBack()
  {
    var cut = AtMission(3);
    PlayUntil(cut, () => cut.FindAll("[data-testid=bid-pad]").Count > 0);
    NextTap(cut);
    cut.Find("[data-testid=bid-Pass]").Click();
    NextTap(cut);
    Said(cut).Should().Contain("so don’t pass");

    cut.Find(Back).Click();

    NextTap(cut);
    cut.FindAll($"[data-testid=bid-pad] {Tap}").Should().HaveCount(6, "every bid is open again");
    cut.Find("[data-testid=bid-Three]").Click();
    NextTap(cut);
    Said(cut).Should().Contain("so 3 fits");
  }

  /// <summary>A tap too soon: BACK needn't wait for the cards it set off, and they don't go on behind it.</summary>
  [Fact]
  public void TakeATapBackWhileItsCardsStillMove()
  {
    var cut = AtMission(1);
    PlayUntil(cut, () => cut.FindAll($"[data-testid=hand] {Tap}[data-testid=card-9C]").Count > 0);
    var before = Shown(cut);
    TapNext(cut);
    cut.FindAll(Tap).Should().BeEmpty("the others play");

    cut.Find(Back).Click();
    NextTap(cut);
    cut.InvokeAsync(() => Clock.Advance(TimeSpan.FromMinutes(1)));

    Shown(cut).Should().Be(before);
  }

  /// <summary>BACK in the very moment a card's time is up: the lesson goes back, and not on again behind it.</summary>
  [Fact]
  public void GoBackInTheVeryMomentTheTimeIsUp()
  {
    var cut = AtMission(1);
    NextTap(cut);
    var before = Shown(cut);
    TapNext(cut);

    cut.InvokeAsync(() =>
    {
      // The time runs out while the page is busy with the tap: it hears of it just after it has gone back.
      Task.Run(() => Clock.Advance(TimeSpan.FromMilliseconds(650))).Wait(TimeSpan.FromSeconds(5));
      return cut.Find(Back).ClickAsync(new());
    });
    NextTap(cut);
    cut.InvokeAsync(() => Clock.Advance(TimeSpan.FromMinutes(1)));

    Shown(cut).Should().Be(before);
  }

  [Fact]
  public void GoOneStepBackOnADoubleTap()
  {
    var cut = AtMission(1);
    TapNext(cut);
    NextTap(cut);
    TapNext(cut);
    NextTap(cut);
    var once = StepOf(cut);

    cut.Find(Back).Click();
    cut.Find(Back).Click();

    NextTap(cut);
    StepOf(cut).Should().NotBe(once);
    cut.FindAll(Back).Should().HaveCount(1, "the mission's first step is one more back");
  }

  [Theory]
  [InlineData("en", "BACK")]
  [InlineData("es", "ATRÁS")]
  public void NameTheWayBack(string language, string name)
  {
    var cut = AtMission(5, language == "es" ? Words.Spanish : Words.English);
    TapNext(cut);

    TextOf(cut.Find(Back)).Should().Be(name);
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

  // ---- The path ----

  private static LessonPlace Done(int missions, LessonStop? now = null, params LessonStop[] past) =>
    new() { Done = missions, Open = now is { } at ? new(FirstGameScript.Missions[missions].Shape, at, past) : null };

  private static IReadOnlyList<string?> StatesOn(IRenderedComponent<Learn> cut) =>
    [.. Enumerable.Range(1, 5).Select(n => cut.Find($"[data-testid=mission-{n}]").GetAttribute("data-state"))];

  [Fact]
  public void OpenThePathWithTheFirstMissionBegunAndTheOthersLocked()
  {
    Session.Name = "Ann";
    var cut = Opened();

    WinTheFirstTrick(cut);

    StatesOn(cut).Should().Equal("now", "later", "later", "later", "later");
    TextOf(cut.Find("[data-testid=mission-1]")).Should().Contain("Win a trick").And.Contain("Go on: tap 3 of 6", "the first screen's two are made");
    TextOf(cut.Find("[data-testid=mission-3]")).Should().Contain("After mission 2");
    cut.FindAll("[data-testid=mission-path] button[disabled]").Should().HaveCount(5, "four missions, and the real game");
    TextOf(cut.Find("[data-testid=missions-done]")).Should().Be("0 of 5 missions done");
  }

  [Fact]
  public void ComeBackToThePathAndNotToTheFirstScreen()
  {
    var cut = BackAt(Done(2));

    SceneOf(cut).Should().Be("Path");
    StatesOn(cut).Should().Equal("done", "done", "now", "later", "later");
    TextOf(cut.Find("[data-testid=mission-3]")).Should().Contain("Start: 8 taps");
  }

  /// <summary>Left in the middle of a mission: the path says which tap, the table is as it was, and BACK still works.</summary>
  [Fact]
  public void GoOnAtTheTapWhereTheLearnerLeft()
  {
    var cut = BackAt(Done(1));
    NextTap(cut).Click();
    TapNext(cut);
    TapNext(cut);
    NextTap(cut);
    var left = Shown(cut);
    var kept = Kept();
    kept.Open!.Past.Should().HaveCount(2);

    var again = BackAt(kept);
    TextOf(again.Find("[data-testid=mission-2]")).Should().Contain("Go on: tap 3 of 6");
    NextTap(again).Click();

    NextTap(again);
    Shown(again).Should().Be(left);
    again.Find(Back).Click();
    NextTap(again);
    StepOf(again).Should().Be(FormattableString.Invariant($"{kept.Open.Past[^1].At}"));
  }

  [Theory]
  [InlineData("another shape", 4)]
  [InlineData(null, 0)]    // nothing is asked there
  [InlineData(null, 99)]
  public void StartAMissionOverThatIsNotWhatItWas(string? shape, int at)
  {
    var place = new LessonPlace { Done = 3, Open = new(shape ?? FirstGameScript.Missions[3].Shape, new(at == 0 ? 3 : at), []) };
    place.Known()!.Open.Should().BeNull();

    var cut = BackAt(place);

    TextOf(cut.Find("[data-testid=mission-4]")).Should().Contain("Start: 5 taps");
  }

  [Theory]
  [InlineData("not json")]
  [InlineData("""{"done":9}""")]
  [InlineData("""{"done":null}""")]
  [InlineData("null")]
  public void StartOnTheFirstScreenWithAPlaceThatMakesNoSense(string kept)
  {
    JSInterop.Setup<string?>("localStorage.getItem", LessonMemory.StorageKey).SetResult(kept);

    SceneOf(Opened()).Should().Be("FirstTrick");
  }

  /// <summary>Played again, a mission pays its reward again and moves nothing: not the place, and not the mission left open.</summary>
  [Fact]
  public void PlayAFinishedMissionAgain()
  {
    var place = Done(3, new(1));
    var cut = BackAt(place);

    cut.Find("[data-testid=mission-2]").Click();
    PlayUntil(cut, () => SceneOf(cut) == "Reward");
    NextTap(cut).Click();

    StatesOn(cut).Should().Equal("done", "done", "done", "now", "later");
    TextOf(cut.Find("[data-testid=mission-4]")).Should().Contain("Start: 5 taps");
    JSInterop.Invocations["localStorage.setItem"].Should().NotContain(i => Equals(i.Arguments[0], LessonMemory.StorageKey));
  }

  [Fact]
  public void PlayTheFirstMissionAgainFromItsFirstScreen()
  {
    var cut = BackAt(Done(1));

    cut.Find("[data-testid=mission-1]").Click();

    SceneOf(cut).Should().Be("FirstTrick");
    TextOf(cut.Find("[data-testid=i-know-how]")).Should().Be("Back to the missions");
    NextTap(cut).Click();
    RunUntil(cut, () => cut.FindAll(GoOn).Count > 0);
    cut.Find(GoOn).Click();
    SceneOf(cut).Should().Be("Table");
    Api.Usage.Should().NotContain(u => u.Event == "LearnStarted", "the lesson was started before");

    // The steps called off by leaving end on their own time, so each tap may wait for them.
    cut.Find("[data-testid=leave-mission]").Click();
    cut.WaitForElement("[data-testid=mission-1]").Click();
    cut.WaitForElement("[data-testid=i-know-how]").Click();
    cut.WaitForState(() => SceneOf(cut) == "Path");
  }

  [Fact]
  public void LeaveAMissionForThePathAndFindItWhereItWas()
  {
    var cut = BackAt(Done(3));
    NextTap(cut).Click();
    TapNext(cut);
    NextTap(cut);
    var step = StepOf(cut);

    cut.Find("[data-testid=leave-mission]").Click();

    TextOf(cut.Find("[data-testid=mission-4]")).Should().Contain("Go on: tap 2 of 5");
    NextTap(cut).Click();
    NextTap(cut);
    StepOf(cut).Should().Be(step);
  }

  /// <summary>The path open in two tabs: the one left behind goes on from what the other has done, and never takes it back.</summary>
  [Fact]
  public void KeepWhatAnotherTabHasDone()
  {
    var cut = BackAt(Done(0));
    NextTap(cut).Click();
    NextTap(cut);

    Keep(Done(3, new(FirstGameScript.Missions[3].Steps.ToList().FindIndex(s => s.Tap is not null))));   // the other tab, meanwhile
    PlayUntil(cut, () => SceneOf(cut) == "Reward");
    Kept().Should().Match<LessonPlace>(p => p.Done == 3 && p.Open != null);
    NextTap(cut).Click();

    StatesOn(cut).Should().Equal("done", "done", "done", "now", "later");
    Api.Usage.Should().NotContain(u => u.Event == "LearnFinished");
  }

  [Fact]
  public void StayLeftWhenAnotherTabGoesOn()
  {
    var cut = BackAt(Done(1) with { Back = true });
    Keep(Done(1) with { Back = false });

    NextTap(cut).Click();
    NextTap(cut);

    Kept().Should().Match<LessonPlace>(p => !p.Back && p.Open != null);
  }

  /// <summary>By name: a mission this version doesn't have counts for nothing, and one left out before the last one finished is behind them.</summary>
  [Theory]
  [InlineData("""{"done":[]}""", 0)]
  [InlineData("""{"done":["gone"]}""", 0)]
  [InlineData("""{"done":["trick","gone","bid"]}""", 3)]
  [InlineData("""{"done":["trick","trump","bid","set","hoss","gone"]}""", 5)]
  public void ReadTheMissionsDoneByName(string kept, int done) =>
    System.Text.Json.JsonSerializer.Deserialize<LessonPlace>(kept, System.Text.Json.JsonSerializerOptions.Web)!.Known()!.Done.Should().Be(done);

  /// <summary>Both are the learner's own word, so the landing page doesn't bring them back; it says how far they are.</summary>
  [Theory]
  [InlineData("leave-path", false)]
  [InlineData("learn-skip", true)]
  public void LeaveThePath(string button, bool skipped)
  {
    var cut = BackAt(Done(1) with { Back = true });

    cut.Find($"[data-testid={button}]").Click();

    Navigation.Uri.Should().Be("http://localhost/");
    Services.GetRequiredService<FirstVisit>().KnowsHow.Should().BeTrue();
    Api.Usage.Any(u => u.Event == "LearnSkipped").Should().Be(skipped);
    Kept().Should().Match<LessonPlace>(p => !p.Back && p.Done == 1);
  }

  [Fact]
  public void AskTheNameOfALearnerWhoseNameIsGone()
  {
    Keep(Done(2));
    var cut = Opened();

    SceneOf(cut).Should().Be("Name");
    cut.Find("[data-testid=learn-name-field]").Input("Ann");
    cut.Find("[data-testid=learn-name]").Submit();

    cut.WaitForAssertion(() => StatesOn(cut).Should().Equal("done", "done", "now", "later", "later"));
  }

  /// <summary>The wooden table has the country road, neon its boulevard, and a look changed on the way is drawn anew.</summary>
  [Fact]
  public void DrawThePathInTheTablesLook()
  {
    var themes = Services.GetRequiredService<Hoss.Ui.Theme.ThemeService>();
    var drawing = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-missions.js");
    drawing.Mode = JSRuntimeMode.Loose;
    var cut = BackAt(Done(2));
    drawing.Invocations["drawRoad"].Single().Arguments[1].Should().Be("country");
    cut.Find("[data-testid=mission-path]").GetAttribute("data-look").Should().Be("country");

    cut.InvokeAsync(() => themes.Select("neon"));

    cut.WaitForAssertion(() => drawing.Invocations["drawRoad"].Last().Arguments[1].Should().Be("vegas"));
    cut.Find("[data-testid=mission-2]").Click();
    PlayUntil(cut, () => SceneOf(cut) == "Reward");
    drawing.Invocations["playReward"].Single().Arguments.Skip(1).Should().Equal("vegas", 2, "SET", "AD");
    NextTap(cut).Click();
    drawing.Invocations["walk"].Should().BeEmpty("the marker stands where it stood");
  }

  [Fact]
  public void WalkOnAfterAReward()
  {
    var drawing = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-missions.js");
    drawing.Mode = JSRuntimeMode.Loose;
    var cut = BackAt(Done(2));

    NextTap(cut).Click();
    PlayUntil(cut, () => SceneOf(cut) == "Reward");
    TextOf(cut.Find("[data-testid=learn-reward]")).Should().Contain("MISSION 3 OF 5").And.Contain("A bid is how many tricks you promise.");
    NextTap(cut).Click();

    cut.WaitForAssertion(() => drawing.Invocations["walk"].Single().Arguments.Skip(1).Should().Equal(2, 3));
    cut.FindAll("[data-testid=learn-end]").Should().BeEmpty();
  }

  /// <summary>The lesson works without its drawings: the words and the buttons are the page's own.</summary>
  [Fact]
  public void GoOnWithoutTheDrawings()
  {
    JSInterop.SetupModule("./_content/Hoss.Ui/hoss-missions.js").SetupVoid(_ => true).SetException(new Microsoft.JSInterop.JSException("no drawing today"));
    var cut = BackAt(Done(4));

    NextTap(cut).Click();
    PlayUntil(cut, () => SceneOf(cut) == "Reward");
    NextTap(cut).Click();

    cut.WaitForElement("[data-testid=learn-end]");
  }

  [Fact]
  public void OpenAtAMissionForTryingItOut()
  {
    var cut = AtMission(5);

    cut.Find("[data-testid=learn]").GetAttribute("data-mission").Should().Be("5");
    PlayUntil(cut, () => SceneOf(cut) == "Reward");
    NextTap(cut).Click();
    StatesOn(cut).Should().Equal("now", "later", "later", "later", "later");
    Api.Usage.Should().NotContain(u => u.Event == "LearnFinished", "a mission tried out finishes nothing");
  }

  private IRenderedComponent<Learn> AtTheEnd()
  {
    var cut = BackAt(Done(5));
    cut.Find("[data-testid=a-real-game]").Click();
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

  private IRenderedComponent<Learn> AskedForARealOneWhileIn(GameResponse game)
  {
    JSInterop.Setup<string?>("localStorage.getItem", SeatMemory.StorageKey)
      .SetResult(System.Text.Json.JsonSerializer.Serialize(new RememberedSeat(Code, 1, "Ana", "tok-ana"), System.Text.Json.JsonSerializerOptions.Web));
    Api.Reply(HttpMethod.Post, PlayWithBots.Route, new { gameId = 777002, playerId = 1, team = "NorthSouth", seat = 0, seatToken = "token" });
    Api.Game = game;
    var cut = AtTheEnd();
    cut.Find("[data-testid=play-a-real-one]").Click();
    return cut;
  }

  [Fact]
  public void AskBeforeARealGameTakesTheSeatOfOneStillGoing()
  {
    var cut = AskedForARealOneWhileIn(AnasTurnToFollowSpades());

    TextOf(cut.WaitForElement("[data-testid=resume-ask-title]")).Should().Be($"You're still in game {Code}");
    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post && r.PathAndQuery == PlayWithBots.Route, "nothing starts before the player answers");

    cut.Find(".ask-scrim").Click();
    cut.FindAll("[data-testid=resume-ask]").Should().BeEmpty("the question goes away, and the card stays");

    cut.Find("[data-testid=play-a-real-one]").Click();
    cut.WaitForElement("[data-testid=resume-ask-new]").Click();
    cut.WaitForAssertion(() => Navigation.Uri.Should().Contain("/games/777002/play"));
  }

  [Fact]
  public void GoBackToTheGameStillGoing()
  {
    var cut = AskedForARealOneWhileIn(AnasTurnToFollowSpades());

    cut.WaitForElement("[data-testid=resume-ask-resume]").Click();

    Navigation.Uri.Should().Be($"http://localhost/games/{Code}/play?playerId=1");
  }

  [Fact]
  public void GoBackToTheLobbyOfAGameNotStartedYet()
  {
    var cut = AskedForARealOneWhileIn(Game(Code, Player(1, "Ana", 0), Player(2, "Ben", 1)));

    cut.WaitForElement("[data-testid=resume-ask-resume]").Click();

    Navigation.Uri.Should().Be($"http://localhost/games/{Code}?playerId=1");
  }

  [Theory]
  [InlineData("over")]
  [InlineData("someone else's")]
  [InlineData("unknown")]
  public void StartTheRealGameAtOnceWhenTheLastOneIsOver(string last)
  {
    var game = AnasTurnToFollowSpades();
    if (last == "unknown")
      Api.Reply(HttpMethod.Get, $"/api/games/{Code}", System.Net.HttpStatusCode.ServiceUnavailable);
    var cut = AskedForARealOneWhileIn(last switch { "over" => game with { Stage = GameStage.Finished }, "unknown" => game, _ => Game(Code, Player(2, "Ben", 1)) });

    cut.WaitForAssertion(() => Navigation.Uri.Should().Contain("/games/777002/play"));
    cut.FindAll("[data-testid=resume-ask]").Should().BeEmpty();
  }

  [Fact]
  public void GoHomeWithNotNow()
  {
    var cut = AtTheEnd();

    cut.Find("[data-testid=learn-home]").Click();

    Navigation.Uri.Should().Be("http://localhost/");
  }
}
