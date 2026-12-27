using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.PlayWithBots;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Features;

/// <summary>
/// LEARN TO PLAY behind the LearnMode flag (owner decision 1): a quiet link on the landing page opens a real Easy bot
/// table as a one-hand lesson, where the coach's steps appear (and only there: never on a normal table). Every bubble
/// can be dismissed and SKIP is always on screen. With the flag off: no link and no coach, even with the lesson's URL.
/// </summary>
public sealed class LearnModeShould : UiTest
{
  private const int Ana = 1;
  private const int NewGame = 777002;

  private void FlagOn() => Flags.Set(new Dictionary<string, bool> { [HossFeatures.LearnMode] = true });

  // ---- The landing page ----

  private IRenderedComponent<Home> Landing(string? name = "Alice")
  {
    var cut = Render<Home>();
    if (name is not null)
      cut.Find("input[placeholder='Your name']").Input(name);
    return cut;
  }

  private void ScriptATableOfBots()
  {
    Api.Reply(HttpMethod.Post, PlayWithBots.Route,
      new { gameId = NewGame, playerId = Ana, team = "EastWest", seat = 1, seatToken = "token" });
    Api.Game = Game(NewGame, Player(Ana, "Alice", 1));
  }

  private JsonElement TableAsked() =>
    JsonDocument.Parse(Api.Requests.Single(r => r.Method == HttpMethod.Post && r.PathAndQuery == PlayWithBots.Route).Body!).RootElement;

  [Fact]
  public void OfferNoLessonWhileTheFlagIsOff()
  {
    Landing().FindAll("[data-testid=learn-to-play]").Should().BeEmpty();
  }

  [Fact]
  public void OfferTheLessonAsAQuietLinkNotAThirdTile()
  {
    FlagOn();

    var cut = Landing();

    TextOf(cut.Find("[data-testid=learn-to-play]")).Should().Be("New to Hoss? LEARN TO PLAY");
    cut.FindAll(".tile").Should().HaveCount(2);
  }

  [Fact]
  public void OfferTheLessonWhenTheFlagIsSwitchedOnWithThePageOpen()
  {
    var cut = Landing();

    cut.InvokeAsync(FlagOn);

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=learn-to-play]").Should().HaveCount(1));
  }

  [Fact]
  public void DealAnEasyBotTableAndOpenItAsALessonWithGuidedOn()
  {
    FlagOn();
    ScriptATableOfBots();
    var cut = Landing();

    cut.Find("[data-testid=learn-to-play]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().EndWith($"/games/{NewGame}/play?playerId={Ana}&learn=true"));
    Api.Requests.Where(r => r.Method == HttpMethod.Post && r.PathAndQuery != "/api/usage").Should().ContainSingle("one call deals the lesson's table");
    TableAsked().GetProperty("learn").GetBoolean().Should().BeTrue("the server sets the lesson's table up: Easy bots");
    TableAsked().GetProperty("level").GetString().Should().Be("Easy");
    Settings.Guided.Should().BeTrue("a lesson fades the cards you can't play");
  }

  [Fact]
  public void SeatTheLearnerAsTheFirstDealerWithABotPartnerAcross()
  {
    FlagOn();
    ScriptATableOfBots();
    var cut = Landing();

    cut.Find("[data-testid=learn-to-play]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().Contain("learn=true"));
    // Seat 1 deals the first hand (rules section 4): the learner sits there, on East-West, so the table waits for their DEAL.
    // The server seats a lesson that way (PlayWithBotsDecider); the app asks for it on East-West too.
    TableAsked().GetProperty("team").GetString().Should().Be("EastWest");
    TableAsked().GetProperty("name").GetString().Should().Be("Alice");
  }

  [Fact]
  public void AskForANameBeforeTheLesson()
  {
    FlagOn();
    var cut = Landing(name: null);

    cut.Find("[data-testid=learn-to-play]").Click();

    cut.Find("[data-testid=name-first]");
    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
  }

  // ---- The coach at the table ----

  private IRenderedComponent<Game> Table(GameResponse game, bool lesson = true, Words? words = null)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}" + (lesson ? "&learn=true" : ""));
    var cut = Render<Game>(p =>
    {
      p.Add(g => g.GameId, Code);
      if (words is not null)
        p.AddCascadingValue(words);
    });
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  private static GameResponse OthersBidding() => Bidding(dealer: 0, current: 2, (1, Bid.Two));

  private static GameResponse FirstTrick(params string[] hand) =>
    Playing(hand, current: 1, leader: 1, plays: [], trump: Suit.Hearts) with { TricksTaken = new TricksView(0, 0), LastTrick = null };

  private static string Title(IRenderedComponent<Game> cut) => cut.Find("[data-testid=coach-title]").TextContent;

  private async Task MoveOnAsync(IRenderedComponent<Game> cut, GameResponse next)
  {
    Api.Game = next;
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
  }

  [Fact]
  public void CoachALessonTableOneStepAtATime()
  {
    FlagOn();

    var cut = Table(OthersBidding());

    cut.WaitForAssertion(() => Title(cut).Should().Be("BIDDING"));
    cut.FindAll("[data-testid=coach-tip]").Should().HaveCount(1);
    TextOf(cut.Find("[data-testid=coach-ok]")).Should().Be("GOT IT");
    TextOf(cut.Find("[data-testid=coach-skip]")).Should().Be("SKIP");
  }

  [Fact]
  public void SitTheCoachInItsOwnRowNeverOnTheFelt()
  {
    FlagOn();

    var cut = Table(OthersBidding());

    // Owner, 2026-12-16: its own row above your name, so the trick keeps its places and sizes.
    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-row] [data-testid=coach-tip]"));
    cut.FindAll("[data-testid=table] [data-testid=coach]").Should().BeEmpty();
  }

  [Fact]
  public void IntroduceThePartnerAndTheOtherTeamBeforeTheFirstDeal()
  {
    FlagOn();

    var cut = Table(Dealt(GameStage.ReadyToDeal, dealer: 0));

    cut.WaitForAssertion(() => Title(cut).Should().Be("YOUR TABLE"));
    TextOf(cut.Find("[data-testid=table-seat-top] [data-testid=coach-seat-tag]")).Should().Be("YOUR PARTNER");
    TextOf(cut.Find("[data-testid=table-seat-left] [data-testid=coach-seat-tag]")).Should().Be("THEM");
    TextOf(cut.Find("[data-testid=table-seat-right] [data-testid=coach-seat-tag]")).Should().Be("THEM");
  }

  [Fact]
  public void PointAtDealOnceTheTableIsIntroduced()
  {
    FlagOn();
    var cut = Table(Dealt(GameStage.ReadyToDeal, dealer: 0));
    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-ok]"));

    cut.Find("[data-testid=coach-ok]").Click();

    cut.WaitForAssertion(() => Title(cut).Should().Be("DEAL"));
    cut.FindAll("[data-testid=coach-ok]").Should().BeEmpty("an action step moves on when the move is made");
    cut.FindAll("[data-testid=coach-seat-tag]").Should().BeEmpty();
    Clock.Advance(TimeSpan.FromSeconds(5));   // the pairing reveal plays first; the deal button follows it (#337)
    cut.WaitForAssertion(() => cut.Find("[data-testid=deal]").GetAttribute("data-coach").Should().Be("focus"));
  }

  [Fact]
  public void LightUpTheSuggestedBidAndOnlyThat()
  {
    FlagOn();

    // The lesson's reads ask for the server's advice, which the bubble words and the pad lights up.
    var cut = Table(AnasBidToBeatThree() with { Advice = new Advice(AdviceReason.TooWeak) { Bid = Bid.Pass, Trump = Suit.Hearts, Tricks = 3 } });

    cut.WaitForAssertion(() => Title(cut).Should().Be("YOUR BID"));
    Api.Requests.Should().Contain(r => r.PathAndQuery.EndsWith("&advice=true", StringComparison.Ordinal));
    cut.FindAll("[data-coach=focus]").Select(e => e.GetAttribute("data-testid")).Should().Equal("bid-Pass");
    cut.Find("[data-testid=bid-Four]").HasAttribute("disabled").Should().BeFalse("anything legal can still be bid");
  }

  /// <summary>A Hoss has to be answered in a few seconds, except by a learner: the table is held until they have.</summary>
  [Fact]
  public void HoldTheTableWhileTheLearnerAnswersAHoss()
  {
    FlagOn();
    var cut = Table(EveryoneAskedAboutDeesHoss(current: 0));
    cut.WaitForAssertion(() => Hub.Holds.Select(h => h.Hold).Should().Equal(true));
    cut.FindAll("[data-testid=answer-time]").Should().BeEmpty("the learner has time to read");

    cut.InvokeAsync(() => MoveOnAsync(cut, Dealt(GameStage.SelectingTrump, dealer: 0, current: 3, hand: ["AH", "JH", "9C"]) with { WinningBid = new BidView(4, 3, Bid.Hoss) }));

    cut.WaitForAssertion(() => Hub.Holds.Select(h => h.Hold).Should().Equal(true, false));
  }

  [Fact]
  public void DropAStepWhoseMomentHasPassed()
  {
    FlagOn();
    var cut = Table(OthersBidding());
    cut.WaitForAssertion(() => Title(cut).Should().Be("BIDDING"));

    cut.InvokeAsync(() => MoveOnAsync(cut, AnasBidToBeatThree()));

    cut.WaitForAssertion(() => Title(cut).Should().Be("YOUR BID"));
  }

  [Fact]
  public void LightUpTheStrongestSuitThenConfirm()
  {
    FlagOn();
    var cut = Table(Dealt(GameStage.SelectingTrump, current: 0, hand: ["AH", "JH", "9C"])
      with { WinningBid = new BidView(Ana, 0, Bid.Three), Advice = new Advice(AdviceReason.StrongestSuit) { Trump = Suit.Hearts } });
    cut.WaitForAssertion(() => Title(cut).Should().Be("NAME TRUMP"));
    cut.Find("[data-testid=trump-suit-Hearts]").GetAttribute("data-coach").Should().Be("focus");

    cut.Find("[data-testid=trump-suit-Hearts]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=confirm-trump]").GetAttribute("data-coach").Should().Be("focus"));
  }

  [Fact]
  public void LightUpTheSuggestedCard()
  {
    FlagOn();

    var cut = Table(AnasTurnToFollowSpades() with { Advice = new Advice(AdviceReason.CantWin) { Card = Card.Parse("10S") } });

    cut.WaitForAssertion(() => Title(cut).Should().Be("FOLLOW SUIT"));
    cut.FindAll("[data-testid=hand] [data-coach=focus]").Select(e => e.GetAttribute("data-testid")).Should().Equal("card-10S");
  }

  private static GameResponse PartnerWinningWithBenStillToPlay() =>
    Playing(["KS", "QS", "AH"], current: 0, leader: 2, plays: [(2, "10S"), (3, "9S")], trump: Suit.Spades)
      with { Advice = new Advice(AdviceReason.OvertakePartner) { Card = Card.Parse("KS"), NextOpponent = new Seat(1) } };

  [Fact]
  public void SayWhyToTakeTheTrickFromAWinningPartner()
  {
    FlagOn();

    var cut = Table(PartnerWinningWithBenStillToPlay());

    cut.WaitForAssertion(() => Title(cut).Should().Be("FOLLOW SUIT"));
    cut.Find("[data-testid=coach-text]").TextContent.Should().EndWith($"Cy is winning, but Ben plays after you: take it with K{CardText.Symbol(Suit.Spades)} to keep it.");
    cut.FindAll("[data-testid=hand] [data-coach=focus]").Select(e => e.GetAttribute("data-testid")).Should().Equal("card-KS");
  }

  [Fact]
  public void SayWhyToTakeTheTrickFromAWinningPartnerInSpanish()
  {
    FlagOn();

    var cut = Table(PartnerWinningWithBenStillToPlay(), words: Words.Spanish);

    cut.WaitForAssertion(() => Title(cut).Should().Be("SIGUE EL PALO"));
    cut.Find("[data-testid=coach-text]").TextContent.Should().EndWith($"Cy va ganando, pero Ben juega después de ti: gánala con K{CardText.Symbol(Suit.Spades)} para asegurarla.");
  }

  [Fact]
  public void LayTheTrumpLadderOnTheFeltThenTheOtherSuits()
  {
    FlagOn();
    var cut = Table(FirstTrick("9D", "JD", "AH", "KS"));
    cut.WaitForAssertion(() => cut.Find("[data-testid=table] [data-testid=coach-ladder]"));

    var ladder = cut.Find("[data-testid=coach-ladder]");
    ladder.GetAttribute("data-part").Should().Be("Trump");
    cut.FindAll("[data-testid=coach-ladder] [data-testid^=card-]").Select(e => e.GetAttribute("data-testid"))
      .Should().Equal("card-JH", "card-JD", "card-AH", "card-KH", "card-QH", "card-10H", "card-9H");
    cut.FindAll("[data-testid=ladder-bar]").Select(TextOf).Should().Equal("RIGHT BAR", "LEFT BAR");
    cut.FindAll("[data-testid=hand] [data-coach=focus]").Select(e => e.GetAttribute("data-testid")).Should().BeEquivalentTo(["card-JD", "card-AH"]);
    TextOf(cut.Find("[data-testid=coach-ok]")).Should().Be("NEXT");

    cut.Find("[data-testid=coach-ok]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-ladder]").GetAttribute("data-part").Should().Be("OtherSuits"));
    cut.FindAll("[data-testid=ladder-missing]").Should().ContainSingle("diamonds lost its jack to trump");
  }

  [Fact]
  public void ShowTheTrumpLadderOnceTheLearnerHasNamedTrump()
  {
    FlagOn();
    var cut = Table(Dealt(GameStage.SelectingTrump, current: 0, hand: ["AH", "JH", "9C"]) with { WinningBid = new BidView(Ana, 0, Bid.Three) });
    cut.WaitForAssertion(() => Title(cut).Should().Be("NAME TRUMP"));

    cut.InvokeAsync(() => MoveOnAsync(cut, FirstTrick("AH", "JH", "9C")));

    cut.WaitForAssertion(() => Title(cut).Should().StartWith("TRUMP IS "));
    cut.Find("[data-testid=coach-ladder]").GetAttribute("data-part").Should().Be("Trump");
  }

  /// <summary>
  /// A GOT IT that arrives after its step was replaced (#248): the learner taps GOT IT on NAMING TRUMP as the bot names
  /// trump, and the tap reaches the server once the trump ladder has taken the step's place (the page drew the ladder,
  /// the browser had not yet). The tap answers the step it was tapped on, never the ladder the learner has not seen.
  /// </summary>
  [Fact]
  public void KeepTheLadderUpWhenTheGotItOfTheStepItReplacedArrivesLate()
  {
    var lesson = new Lesson(Session, VisitUsage, Hub, Code);
    lesson.Follow(TableView.For(Dealt(GameStage.SelectingTrump, current: 1, hand: ["9D", "JD", "AH", "KS"]) with { WinningBid = new BidView(2, 1, Bid.Three) }, Ana), paused: false)
      !.Title.Should().Be("NAMING TRUMP");
    var firstTrick = TableView.For(FirstTrick("9D", "JD", "AH", "KS"), Ana);
    lesson.Follow(firstTrick, paused: false)!.Tip.Should().Be(CoachTip.Ladder);

    lesson.Dismiss(firstTrick, CoachTip.Trump);

    lesson.Line!.Tip.Should().Be(CoachTip.Ladder, "the ladder has not been seen yet");
  }

  [Fact]
  public void HoldTheBotsWhileTheLadderIsUpAndLetThemGoAfter()
  {
    FlagOn();
    var cut = Table(FirstTrick("9D", "JD"));
    cut.WaitForAssertion(() => Hub.Holds.Select(h => (h.GameId, h.PlayerId, h.Hold)).Should().Equal((Code, Ana, true)));
    Hub.Holds[0].Token.Should().Be(Session.Token, "the seat's token proves the learner's seat");

    cut.Find("[data-testid=coach-ok]").Click();   // NEXT: the other suits, still held
    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-ladder]").GetAttribute("data-part").Should().Be("OtherSuits"));
    cut.Find("[data-testid=coach-ok]").Click();   // GOT IT

    cut.WaitForAssertion(() => Hub.Holds.Select(h => h.Hold).Should().Equal(true, true, false));
    cut.FindAll("[data-testid=coach-ladder]").Should().BeEmpty();
  }

  [Fact]
  public void LetTheBotsGoWhenTheLessonIsSkipped()
  {
    FlagOn();
    var cut = Table(FirstTrick("9D", "JD"));
    cut.WaitForAssertion(() => Hub.Holds.Should().ContainSingle());

    cut.Find("[data-testid=coach-skip]").Click();

    cut.WaitForAssertion(() => Hub.Holds.Select(h => h.Hold).Should().Equal(true, false));
  }

  [Fact]
  public void HoldNothingForAStepOffTheFelt()
  {
    FlagOn();

    var cut = Table(OthersBidding());

    cut.WaitForAssertion(() => Title(cut).Should().Be("BIDDING"));
    Hub.Holds.Should().BeEmpty();
  }

  [Fact]
  public void ShowTheNextStepOnceOneIsDismissed()
  {
    FlagOn();
    var cut = Table(Dealt(GameStage.ReadyToDeal, dealer: 0));
    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-ok]"));

    cut.Find("[data-testid=coach-ok]").Click();

    cut.WaitForAssertion(() => Title(cut).Should().Be("DEAL"));
  }

  [Fact]
  public void KeepSkipOnScreenWhileNoStepIsDue()
  {
    FlagOn();
    var cut = Table(OthersBidding());
    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-ok]"));

    cut.Find("[data-testid=coach-ok]").Click();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=coach-tip]").Should().BeEmpty());
    cut.FindAll("[data-testid=coach-skip]").Should().HaveCount(1);
  }

  [Fact]
  public void EndTheLessonOnSkipAndPlayOnAsANormalGame()
  {
    FlagOn();
    var cut = Table(OthersBidding());
    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-skip]"));

    cut.Find("[data-testid=coach-skip]").Click();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=coach]").Should().BeEmpty());
    Navigation.Uri.Should().EndWith($"/games/{Code}/play?playerId={Ana}");
    cut.FindAll("[data-coach]").Should().BeEmpty("nothing glows in a normal game");
  }

  [Fact]
  public void EndTheLessonWithPlayOnAfterTheHandIsScored()
  {
    FlagOn();
    var cut = Table(Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5));
    cut.WaitForAssertion(() => cut.Find("[data-testid=next-hand]"));
    cut.FindAll("[data-testid=coach-tip]").Should().BeEmpty("the hand summary is over the table: the coach waits for it");

    cut.Find("[data-testid=next-hand]").Click();   // CONTINUE: Dee deals

    cut.WaitForAssertion(() => Title(cut).Should().Be("SCORING"));

    TextOf(cut.Find("[data-testid=coach-ok]")).Should().Be("PLAY ON");
    cut.Find("[data-testid=coach-ok]").Click();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=coach]").Should().BeEmpty());
  }

  [Fact]
  public void NeverCoachANormalTable()
  {
    FlagOn();

    var cut = Table(AnasBidToBeatThree(), lesson: false);

    cut.FindAll("[data-testid=coach]").Should().BeEmpty();
    cut.FindAll("[data-coach]").Should().BeEmpty();
  }

  [Fact]
  public void NeverCoachWhileTheFlagIsOffEvenOnALessonsUrl()
  {
    var cut = Table(AnasBidToBeatThree());

    cut.FindAll("[data-testid=coach]").Should().BeEmpty();
  }

  // ---- Usage events (docs/telemetry.md): what the lesson's funnel is built from ----

  [Fact]
  public void ReportTheLessonStartedWhenItsTableOpens()
  {
    FlagOn();
    ScriptATableOfBots();
    var cut = Landing();

    cut.Find("[data-testid=learn-to-play]").Click();

    cut.WaitForAssertion(() => Api.Usage.Should().Contain(("LearnStarted", null)));
  }

  [Fact]
  public void ReportNothingWhenTheLessonWaitsForAName()
  {
    FlagOn();
    var cut = Landing(name: null);

    cut.Find("[data-testid=learn-to-play]").Click();

    Api.Usage.Should().NotContain(u => u.Event == "LearnStarted");
  }

  [Fact]
  public void ReportEachStepTheCoachShowsOnce()
  {
    FlagOn();
    var cut = Table(OthersBidding());
    cut.WaitForAssertion(() => Title(cut).Should().Be("BIDDING"));

    cut.InvokeAsync(() => MoveOnAsync(cut, AnasBidToBeatThree()));

    cut.WaitForAssertion(() => Title(cut).Should().Be("YOUR BID"));
    cut.WaitForAssertion(() => Api.Usage.Where(u => u.Event!.StartsWith("Coach", StringComparison.Ordinal))
      .Should().Equal(("CoachBidding", null), ("CoachYourBid", null)));
  }

  [Fact]
  public void ReportASkippedLesson()
  {
    FlagOn();
    var cut = Table(OthersBidding());
    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-skip]"));

    cut.Find("[data-testid=coach-skip]").Click();

    cut.WaitForAssertion(() => Api.Usage.Should().Contain(("LearnSkipped", null)));
    Api.Usage.Should().NotContain(u => u.Event == "LearnFinished");
  }

  [Fact]
  public void ReportAFinishedLessonOnPlayOn()
  {
    FlagOn();
    var cut = Table(Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5));
    cut.WaitForAssertion(() => cut.Find("[data-testid=next-hand]"));
    cut.Find("[data-testid=next-hand]").Click();
    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-ok]"));

    cut.Find("[data-testid=coach-ok]").Click();

    cut.WaitForAssertion(() => Api.Usage.Should().Contain(("LearnFinished", null)));
    Api.Usage.Should().NotContain(u => u.Event == "LearnSkipped");
  }
}
