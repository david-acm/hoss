using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.CreateGame;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Features;

/// <summary>
/// LEARN TO PLAY behind the LearnMode flag (owner decision 1): a quiet link on the landing page opens a real Easy bot
/// table as a one-hand lesson, where the coach's bubbles appear (and only there: never on a normal table). Every bubble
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
    Api.Reply(HttpMethod.Post, "/api/games", new CreateGameResponse(NewGame));
    Api.Reply(HttpMethod.Post, $"/api/games/{NewGame}/players",
      new { gameId = NewGame, playerId = Ana, name = "Alice", team = "NorthSouth", seat = 0, seatToken = "token" });
    Api.Reply(HttpMethod.Post, $"/api/games/{NewGame}/players/{Ana}/bots",
      new { gameId = NewGame, playerId = 2, team = "NorthSouth", seat = 2, name = "Ada", level = "Easy" });
    Api.Reply(HttpMethod.Post, $"/api/games/{NewGame}/players/{Ana}/ready", new { gameId = NewGame, playerId = Ana });
    Api.Game = Game(NewGame, Player(Ana, "Alice", 0));
  }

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
    var bots = Api.Requests.Where(r => r.Method == HttpMethod.Post && r.PathAndQuery.EndsWith("/bots")).ToList();
    bots.Should().HaveCount(3);
    bots.Should().OnlyContain(r => JsonDocument.Parse(r.Body!).RootElement.GetProperty("level").GetString() == "Easy");
    Settings.Guided.Should().BeTrue("a lesson fades the cards you can't play");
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

  private IRenderedComponent<Game> Table(GameResponse game, bool lesson = true)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}" + (lesson ? "&learn=true" : ""));
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  [Fact]
  public void CoachALessonTableOneIdeaAtATime()
  {
    FlagOn();

    var cut = Table(AnasBidToBeatThree());

    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-title]").TextContent.Should().Be("BIDDING"));
    cut.FindAll("[data-testid=coach-tip]").Should().HaveCount(1);
    TextOf(cut.Find("[data-testid=coach-ok]")).Should().Be("GOT IT");
    TextOf(cut.Find("[data-testid=coach-skip]")).Should().Be("SKIP");
  }

  [Fact]
  public void SitTheBubbleOnTheFeltWhereItIsPlacedUnderThePartner()
  {
    FlagOn();
    var coach = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-coach.js");
    coach.SetupVoid("place", _ => true).SetVoidResult();

    var cut = Table(AnasBidToBeatThree());

    // Over the felt's middle-top (owner, 2026-12-15): hoss-coach.js sets its top under the partner's badge and bid.
    cut.WaitForAssertion(() => cut.Find("[data-testid=table] [data-testid=coach] [data-testid=coach-tip]"));
    cut.WaitForAssertion(() => coach.VerifyInvoke("place"));
  }

  [Fact]
  public void ShowTheNextIdeaOnceOneIsDismissed()
  {
    FlagOn();
    var cut = Table(AnasBidToBeatThree());
    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-ok]"));

    cut.Find("[data-testid=coach-ok]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-title]").TextContent.Should().Be("GOING HOSS"));
  }

  [Fact]
  public void KeepSkipOnScreenWhileNoIdeaIsDue()
  {
    FlagOn();
    var cut = Table(AnasBidToBeatThree() with { CurrentSeat = 3, Bids = [new(2, 1, Bid.Two), new(3, 2, Bid.Pass)] });
    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-ok]"));

    cut.Find("[data-testid=coach-ok]").Click();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=coach-tip]").Should().BeEmpty());
    cut.FindAll("[data-testid=coach-skip]").Should().HaveCount(1);
  }

  [Fact]
  public void EndTheLessonOnSkipAndPlayOnAsANormalGame()
  {
    FlagOn();
    var cut = Table(AnasBidToBeatThree());
    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-skip]"));

    cut.Find("[data-testid=coach-skip]").Click();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=coach]").Should().BeEmpty());
    Navigation.Uri.Should().EndWith($"/games/{Code}/play?playerId={Ana}");
  }

  [Fact]
  public void EndTheLessonWithPlayOnAfterTheHandIsScored()
  {
    FlagOn();
    var cut = Table(Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5));
    cut.WaitForAssertion(() => cut.Find("[data-testid=next-hand]"));
    cut.FindAll("[data-testid=coach-tip]").Should().BeEmpty("the hand summary is over the table: the coach waits for it");

    cut.Find("[data-testid=next-hand]").Click();   // CONTINUE: Dee deals

    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-title]").TextContent.Should().Be("SCORING"));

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
  public void ReportEachIdeaTheCoachShowsOnce()
  {
    FlagOn();
    var cut = Table(AnasBidToBeatThree());
    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-ok]"));

    cut.Find("[data-testid=coach-ok]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=coach-title]").TextContent.Should().Be("GOING HOSS"));
    cut.WaitForAssertion(() => Api.Usage.Where(u => u.Event!.StartsWith("Coach", StringComparison.Ordinal))
      .Should().Equal(("CoachBidding", null), ("CoachHoss", null)));
  }

  [Fact]
  public void ReportASkippedLesson()
  {
    FlagOn();
    var cut = Table(AnasBidToBeatThree());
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
