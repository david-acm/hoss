using System.Text.RegularExpressions;
using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The card motion is CSS (and a small measuring script) driven by what the table renders, worked out by
/// comparing the view before a change with the view after it: a card new on the felt carries
/// <c>data-arrive-from</c> (its player's side), a trick just taken is kept on the felt as a layer carrying
/// <c>data-collect-to</c> (the winner's side). Nothing animates on first load.
/// </summary>
public sealed partial class CardMotionShould : UiTest
{
  private const int Ana = 1;

  private IRenderedComponent<Game> Open(GameResponse game, int playerId = Ana)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be(game.Stage.ToString()));
    return cut;
  }

  private async Task PushAsync(IRenderedComponent<Game> cut, GameResponse next)
  {
    Api.Game = next;
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
  }

  /// <summary>Ben led Q♠; Cy, Dee and Ana are still to play (hearts trump).</summary>
  private static GameResponse BenLed() => Playing(hand: ["JH", "JD", "AH", "KS", "10S"], current: 2, leader: 1, plays: [(1, "QS")]);

  /// <summary>The mock-up trick completed by Ana's K♠: Dee's A♠ took it, Dee leads the next one.</summary>
  private static GameResponse DeeTookTheTrick(params (int Seat, string Card)[] nextPlays) =>
    Playing(hand: ["JH", "JD", "AH", "10S"], current: nextPlays.Length == 0 ? 3 : 0, leader: 3, plays: nextPlays,
      last: new TrickView(1, [new(1, Card.Parse("QS")), new(2, Card.Parse("9S")), new(3, Card.Parse("AS")), new(0, Card.Parse("KS"))], WonBy: 3))
    with { TricksTaken = new TricksView(NorthSouth: 0, EastWest: 2) };

  private static int Ms(string? style, string variable) =>
    style is not null && Regex.Match(style, $@"{variable}:\s*(\d+)ms") is { Success: true } m ? int.Parse(m.Groups[1].Value) : 0;

  [Fact]
  public void PlaceTheTableAsItIsWhenTheGameOpens()
  {
    var cut = Open(AnasTurnToFollowSpades());

    cut.FindAll("[data-arrive-from]").Should().BeEmpty();
    cut.FindAll("[data-collect-to]").Should().BeEmpty();
  }

  [Fact]
  public async Task SendANewCardInFromTheSeatThatPlayedIt()
  {
    var cut = Open(BenLed());

    await PushAsync(cut, Playing(hand: ["JH", "JD", "AH", "KS", "10S"], current: 3, leader: 1, plays: [(1, "QS"), (2, "9S")]));

    cut.WaitForAssertion(() => cut.Find("[data-testid=trick-top] [data-arrive-from]").GetAttribute("data-arrive-from").Should().Be("top"));
    cut.Find("[data-testid=trick-top] [data-arrive-from] [data-testid=card-9S]").Should().NotBeNull();
    cut.FindAll("[data-testid=trick-left] [data-arrive-from]").Should().BeEmpty("Ben's Q♠ was already on the felt");
  }

  [Fact]
  public async Task SendYourCardFromYourHandAndTakeItOutOfTheHand()
  {
    var cut = Open(Playing(hand: ["JH", "JD", "AH", "KS", "10S"], current: 0, leader: 1, plays: [(1, "QS"), (2, "9S")]));
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players/{Ana}/cards", new { });
    Api.Game = Playing(hand: ["JH", "JD", "AH", "10S"], current: 3, leader: 1, plays: [(1, "QS"), (2, "9S"), (0, "KS")]);

    cut.Find("[data-testid=hand] [data-testid=card-KS]").Click();
    await cut.InvokeAsync(() => cut.Find("[data-testid=play]").Click());

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=hand] [data-testid=card-KS]").Should().BeEmpty());
    cut.Find("[data-testid=trick-bottom] [data-arrive-from=bottom] [data-testid=card-KS]").Should().NotBeNull();
  }

  [Fact]
  public async Task StaggerCardsThatLandTogether()
  {
    var cut = Open(BenLed());

    await PushAsync(cut, Playing(hand: ["JH", "JD", "AH", "KS", "10S"], current: 0, leader: 1, plays: [(1, "QS"), (2, "9S"), (3, "AS")]));

    cut.WaitForAssertion(() => cut.Find("[data-testid=trick-right] [data-arrive-from=right]"));
    var cy = Ms(cut.Find("[data-testid=trick-top] [data-arrive-from]").GetAttribute("style"), "--arrive-delay");
    var dee = Ms(cut.Find("[data-testid=trick-right] [data-arrive-from]").GetAttribute("style"), "--arrive-delay");
    dee.Should().BeGreaterThan(cy, "Dee played after Cy, so her card follows his");
  }

  [Fact]
  public async Task HoldTheTakenTrickThenCollectItToTheWinner()
  {
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, DeeTookTheTrick());

    var collect = cut.WaitForElement("[data-testid=trick-collect]");
    collect.GetAttribute("data-collect-to").Should().Be("right", "Dee, on Ana's right, took it");
    collect.QuerySelector("[data-arrive-from=bottom] [data-testid=card-KS]").Should().NotBeNull("Ana's card lands before the trick goes");
    collect.QuerySelectorAll("[data-arrive-from]").Should().ContainSingle("the other three were already on the felt");
    collect.QuerySelector(".won [data-testid=card-AS]")!.ClassList.Should().Contain("winning");
    Ms(collect.GetAttribute("style"), "--collect-delay").Should().BeGreaterThanOrEqualTo(
      (int)CardMotion.For(HossThemes.Default.Palette).Hold.TotalMilliseconds, "the trick stays readable before it goes");
    cut.FindAll("[data-testid=trick-caption]").Should().BeEmpty();
    cut.Find("[data-testid=trick-area]").ClassList.Should().NotContain("dimmed");
  }

  [Fact]
  public async Task FlyEachCardInOnceEvenWhenItsTrickIsTaken()
  {
    var cut = Open(Playing(hand: ["JH", "JD", "AH", "KS", "10S"], current: 3, leader: 1, plays: [(1, "QS"), (2, "9S")]));
    await PushAsync(cut, AnasTurnToFollowSpades());
    cut.WaitForElement("[data-testid=trick-right] [data-arrive-from=right]");

    await PushAsync(cut, DeeTookTheTrick());

    var collect = cut.WaitForElement("[data-testid=trick-collect]");
    collect.QuerySelectorAll("[data-arrive-from]").Select(e => e.QuerySelector("[data-testid^=card-]")!.GetAttribute("data-testid"))
      .Should().Equal(["card-KS"], "Dee's A♠ landed before; only Ana's K♠ is new");
  }

  [Fact]
  public void ShowALastTrickFoundOnOpeningAsBefore()
  {
    var cut = Open(DeeTookTheTrick());

    cut.FindAll("[data-testid=trick-collect]").Should().BeEmpty();
    cut.Find("[data-testid=trick-caption]").TextContent.Should().Be("LAST TRICK");
    cut.Find("[data-testid=trick-right] [data-testid=card-AS]").Should().NotBeNull();
  }

  [Fact]
  public async Task QueueTheNextLeadBehindTheTrickBeingCollected()
  {
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, DeeTookTheTrick());
    cut.WaitForElement("[data-testid=trick-collect]");

    await PushAsync(cut, DeeTookTheTrick((3, "10H")));

    var lead = cut.WaitForElement("[data-testid=trick-right] [data-arrive-from=right]");
    Ms(lead.GetAttribute("style"), "--arrive-delay").Should().BeGreaterThan(0, "a bot's lead waits for the last trick to clear");
    cut.FindAll("[data-testid=trick-collect] [data-testid^=card-]:not([data-testid=card-tag])").Should().HaveCount(4, "the taken trick finishes its way to Dee");
  }

  [Fact]
  public async Task LeadStraightAwayOnceTheTrickHasGone()
  {
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, DeeTookTheTrick());
    cut.WaitForElement("[data-testid=trick-collect]");
    Clock.Advance(TimeSpan.FromSeconds(5));

    await PushAsync(cut, DeeTookTheTrick((3, "10H")));

    var lead = cut.WaitForElement("[data-testid=trick-right] [data-arrive-from=right]");
    Ms(lead.GetAttribute("style"), "--arrive-delay").Should().Be(0);
    cut.FindAll("[data-testid=trick-collect]").Should().BeEmpty();
  }

  [Fact]
  public async Task NotBringBackATrickAlreadyCollected()
  {
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, DeeTookTheTrick());
    cut.WaitForElement("[data-testid=trick-collect]");
    Clock.Advance(TimeSpan.FromSeconds(5));

    await PushAsync(cut, DeeTookTheTrick());

    cut.FindAll("[data-testid=trick-caption]").Should().BeEmpty("the trick went to Dee; the felt waits for her lead");
    cut.FindAll("[data-testid=table] [data-testid=trick-area] [data-testid^=card-]").Should().BeEmpty();
  }

  [Fact]
  public async Task CollectTheLastTrickOfTheHandBeforeTheSummaryOpens()
  {
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, Scored() with
    {
      LastTrick = new TrickView(1, [new(1, Card.Parse("QS")), new(2, Card.Parse("9S")), new(3, Card.Parse("AS")), new(0, Card.Parse("KS"))], WonBy: 3),
    });

    cut.WaitForElement("[data-testid=trick-collect][data-collect-to=right]");
    cut.FindAll("[data-testid=hand-summary]").Should().BeEmpty("the last trick goes to Dee first");
    cut.FindAll("[data-testid=stage-placeholder]").Should().BeEmpty("the felt shows only the trick being taken");

    await cut.InvokeAsync(() => Clock.Advance(CardMotion.For(HossThemes.Default.Palette).LastTakenTrick));

    cut.WaitForElement("[data-testid=hand-summary]");
  }

  [Fact]
  public async Task MarkTheWinningAndLosingCardsAndSendThePlusOneToTheBar()
  {
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, DeeTookTheTrick());

    var collect = cut.WaitForElement("[data-testid=trick-collect]");
    TextOf(cut.Find("[data-testid=trick-race] [data-testid=trick-plus]")).Should().Be("+1 TRICK");
    collect.QuerySelector("[data-testid=collect-right]")!.ClassList.Should().Contain("winner");
    collect.QuerySelectorAll(".card-motion.won").Should().ContainSingle();
    collect.QuerySelectorAll(".card-motion.lost").Should().HaveCount(3);
  }

  [Fact]
  public async Task HoldATrickInTheHandOnlyForTheUsualHold()
  {
    var motion = CardMotion.For(HossThemes.Default.Palette);
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, DeeTookTheTrick());

    Ms(cut.WaitForElement("[data-testid=trick-collect]").GetAttribute("style"), "--collect-delay")
      .Should().Be((int)(motion.Play + motion.Hold).TotalMilliseconds, "Ana's card lands, then the hold; no extra second mid-hand");
  }

  [Fact]
  public async Task HoldTheHandsLastTrickOneSecondLongerThanTheOthers()
  {
    var motion = CardMotion.For(HossThemes.Default.Palette);
    CardMotion.LastTrickLinger.Should().Be(TimeSpan.FromSeconds(1), "the owner's second");
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, Scored() with { LastTrick = LastTrickToDee });

    var last = cut.WaitForElement("[data-testid=trick-collect][data-collect-to=right]");
    Ms(last.GetAttribute("style"), "--collect-delay").Should().Be((int)(motion.Play + motion.Hold).TotalMilliseconds + 1000,
      "the hand's last trick stays a second longer than the others");
    last.QuerySelector(".won [data-testid=card-AS]")!.ClassList.Should().Contain("winning", "the card that took it is the one lifted");
    motion.LastTakenTrick.Should().Be(motion.TakenTrick + TimeSpan.FromSeconds(1));
  }

  [Fact]
  public async Task OpenTheSummaryOnceTheLastTrickHasGoneWithoutPlayingItAgain()
  {
    var motion = CardMotion.For(HossThemes.Default.Palette);
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, Scored() with { LastTrick = LastTrickToDee });

    await cut.InvokeAsync(() => Clock.Advance(motion.TakenTrick));
    cut.FindAll("[data-testid=hand-summary]").Should().BeEmpty("the last trick is still held its extra second");
    cut.FindAll("[data-testid=trick-collect]").Should().ContainSingle("the trick is only collected, once");
    cut.FindAll("[data-testid=table] [data-testid=trick-right]").Should().BeEmpty("the trick is not laid out on the felt again");

    await cut.InvokeAsync(() => Clock.Advance(CardMotion.LastTrickLinger - TimeSpan.FromMilliseconds(1)));
    cut.FindAll("[data-testid=hand-summary]").Should().BeEmpty();

    await cut.InvokeAsync(() => Clock.Advance(TimeSpan.FromMilliseconds(1)));
    cut.WaitForElement("[data-testid=hand-summary]");
    cut.FindAll("[data-testid=table] [data-testid=trick-right]").Should().BeEmpty("no replay before or under the summary");
    cut.FindAll("[data-testid=hand-dwell-ribbon]").Should().BeEmpty();
    cut.FindAll("[data-testid=hand-dwell-countdown]").Should().BeEmpty();
  }

  [Fact]
  public async Task NotOpenTheSummaryIfTheNextHandIsDealtDuringTheLastTrick()
  {
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, Scored() with { LastTrick = LastTrickToDee });
    await cut.InvokeAsync(() => Clock.Advance(CardMotion.For(HossThemes.Default.Palette).TakenTrick));

    await PushAsync(cut, Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "KS") with { HandNumber = 10 });
    await cut.InvokeAsync(() => Clock.Advance(CardMotion.LastTrickLinger));

    cut.FindAll("[data-testid=hand-summary]").Should().BeEmpty();
  }

  /// <summary>The hand's sixth trick: Ben led Q♠, Cy 9♠, Dee A♠ (takes it), Ana K♠.</summary>
  private static readonly TrickView LastTrickToDee =
    new(1, [new(1, Card.Parse("QS")), new(2, Card.Parse("9S")), new(3, Card.Parse("AS")), new(0, Card.Parse("KS"))], WonBy: 3);

  /// <summary>Ben led Q♠ (hearts trump); Ana holds no J♥, so the right bar is someone else's.</summary>
  private static GameResponse BenLedWithoutTheRightBar(params (int Seat, string Card)[] more) =>
    Playing(hand: ["JD", "AH", "KS", "10S"], current: 2 + more.Length, leader: 1, plays: [(1, "QS"), .. more]);

  [Fact]
  public async Task SlamTheRightBarDownAsItLands()
  {
    var cut = Open(BenLedWithoutTheRightBar());

    await PushAsync(cut, BenLedWithoutTheRightBar((2, "JH")));

    var slam = cut.WaitForElement("[data-testid=trick-top] [data-slam]");
    slam.GetAttribute("data-arrive-from").Should().Be("top", "it still flies in from Cy's side");
    slam.QuerySelector(".slam [data-testid=card-JH]").Should().NotBeNull("the card itself squashes on impact");
    slam.QuerySelector(".slam-impact")!.GetAttribute("aria-hidden").Should().Be("true", "the impact is decoration only");
    cut.Find("[data-testid=trick-top]").ClassList.Should().Contain("slamming", "the slamming card rides above the others");
    cut.FindAll("[data-testid=trick-left] [data-slam]").Should().BeEmpty("Ben's Q♠ is an ordinary card");
  }

  [Fact]
  public async Task LandTheLeftBarWithoutASlam()
  {
    var cut = Open(Playing(hand: ["JH", "AH", "KS", "10S"], current: 2, leader: 1, plays: [(1, "QS")]));

    await PushAsync(cut, Playing(hand: ["JH", "AH", "KS", "10S"], current: 3, leader: 1, plays: [(1, "QS"), (2, "JD")]));

    cut.WaitForElement("[data-testid=trick-top] [data-arrive-from=top] [data-testid=card-JD]");
    cut.FindAll("[data-slam]").Should().BeEmpty("J♦ is the left bar under hearts, not the highest card");
    cut.FindAll(".slam-impact").Should().BeEmpty();
  }

  [Fact]
  public void PlaceARightBarFoundOnOpeningWithoutASlam()
  {
    var cut = Open(BenLedWithoutTheRightBar((2, "JH")));

    cut.Find("[data-testid=trick-top] [data-testid=card-JH]").Should().NotBeNull();
    cut.FindAll("[data-slam]").Should().BeEmpty("nothing moves on first load");
  }

  [Fact]
  public async Task SlamYourOwnRightBarFromYourHand()
  {
    var cut = Open(Playing(hand: ["JH", "JD", "AH", "KH"], current: 0, leader: 2, plays: [(2, "QS"), (3, "9S")]));
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players/{Ana}/cards", new { });
    Api.Game = Playing(hand: ["JD", "AH", "KH"], current: 1, leader: 2, plays: [(2, "QS"), (3, "9S"), (0, "JH")]);

    cut.Find("[data-testid=hand] [data-testid=card-JH]").Click();
    await cut.InvokeAsync(() => cut.Find("[data-testid=play]").Click());

    cut.WaitForElement("[data-testid=trick-bottom] [data-arrive-from=bottom][data-slam] [data-testid=card-JH]");
  }

  [Fact]
  public async Task SlamTheRightBarThatTakesTheTrickBeforeItIsCollected()
  {
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, Playing(hand: ["JD", "AH", "KS", "10S"], current: 0, leader: 0, plays: [],
      last: new TrickView(1, [new(1, Card.Parse("QS")), new(2, Card.Parse("9S")), new(3, Card.Parse("AS")), new(0, Card.Parse("JH"))], WonBy: 0)));

    var collect = cut.WaitForElement("[data-testid=trick-collect]");
    collect.QuerySelector("[data-slam][data-arrive-from=bottom] [data-testid=card-JH]").Should().NotBeNull();
    collect.QuerySelectorAll("[data-slam]").Should().ContainSingle();
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public void KeepTheSlamShortAndInsideTheTricksHold(string name)
  {
    var motion = CardMotion.For(HossThemes.All.Single(t => t.Name == name).Palette);

    motion.Slam.Should().BePositive();
    (motion.Play + motion.Slam).Should().BeLessThan(TimeSpan.FromMilliseconds(1100), "at 1.3x pace the whole slam, flight and impact, stays around a second");
    motion.Slam.Should().BeLessThan(motion.Hold, "the impact is over before a taken trick is gathered: it never delays the trick");
  }

  [Fact]
  public void SlamOnlyTheRightBar()
  {
    CardMotion.Slams(Card.Parse("JH"), Suit.Hearts).Should().BeTrue();
    CardMotion.Slams(Card.Parse("JD"), Suit.Hearts).Should().BeFalse("the left bar");
    CardMotion.Slams(Card.Parse("AH"), Suit.Hearts).Should().BeFalse();
    CardMotion.Slams(Card.Parse("JS"), Suit.Spades).Should().BeTrue();
    CardMotion.Slams(Card.Parse("JH"), null).Should().BeFalse("no trump named, no bars");
  }

  [Fact]
  public void SlamWithoutShakeOrScaleUnderReducedMotion()
  {
    var css = File.ReadAllText(Path.Join(UiSource(), "Components/TrickArea/TrickArea.razor.css"));
    var reduced = css[css.IndexOf("@media (prefers-reduced-motion: reduce)", StringComparison.Ordinal)..];

    css.Should().Contain("hoss-card-slam").And.Contain("hoss-slam-squash");
    reduced.Should().Contain("[data-slam]");
    reduced.Should().Contain(".slam {").And.Contain("hoss-slam-glow", "a plain emphasis: the impact glows and fades where the card lies");
    var glow = css[css.IndexOf("@keyframes hoss-slam-glow", StringComparison.Ordinal)..];
    glow[..glow.IndexOf("}\n}", StringComparison.Ordinal)].Should().NotContain("scale").And.NotContain("translate");
    File.ReadAllText(Path.Join(UiSource(), "wwwroot/hoss-card-motion.js")).Should().Contain("reduced.matches", "the felt never shakes with reduced motion");
  }

  [Fact]
  public async Task TickTheTeamsTrickCountWhenTheTrickLands()
  {
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, DeeTookTheTrick());

    var them = cut.WaitForElement("[data-testid=side-panel] [data-testid=tricks-them][data-ticked]");
    them.QuerySelector(".was")!.TextContent.Should().Be("1");
    them.QuerySelector(".now")!.TextContent.Should().Be("2");
    cut.FindAll("[data-testid=side-panel] [data-testid=tricks-us][data-ticked]").Should().BeEmpty();
    cut.FindAll("[data-testid=table] [data-testid=race-cell][data-ticked]").Should().ContainSingle("the race on the felt moves with it")
      .Which.GetAttribute("data-side").Should().Be("them");
  }

  [Fact]
  public void CountTricksWithoutATickWhenOpened()
  {
    var cut = Render<TricksLine>(p => p.Add(t => t.Us, 0).Add(t => t.Them, 1));

    cut.FindAll("[data-ticked]").Should().BeEmpty();
    cut.Find("[data-testid=tricks-them]").TextContent.Should().Be("1");
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public void MoveACardQuicklyInEveryTheme(string name)
  {
    var motion = CardMotion.For(HossThemes.All.Single(t => t.Name == name).Palette);

    // At the owner's pace (1.3, issue #349) + Option B winning-card spotlight beat (~1,150 ms hold).
    motion.Play.TotalMilliseconds.Should().BeInRange(250, 560, "a single card move stays crisp at 1.3x pace");
    motion.Collect.TotalMilliseconds.Should().BeInRange(250, 580);
    motion.Hold.TotalMilliseconds.Should().BeInRange(900, 1200, "Option B holds the spotlight beat (~1,150 ms)");
    motion.Stagger.Should().BeLessThan(motion.Play);
  }

  [Theory]
  [InlineData("Components/TrickArea/TrickArea.razor.css")]
  [InlineData("Components/TricksLine/TricksLine.razor.css")]
  [InlineData("Components/TrickRace/TrickRace.razor.css")]
  public void GiveEveryCardAnimationAReducedMotionVersion(string file)
  {
    var css = File.ReadAllText(Path.Join(UiSource(), file));

    var animated = Regex.Matches(css, @"@keyframes\s+([\w-]+)").Select(m => m.Groups[1].Value).ToList();
    animated.Should().NotBeEmpty();
    css.Should().Contain("@media (prefers-reduced-motion: reduce)");
    var reduced = css[css.IndexOf("@media (prefers-reduced-motion: reduce)", StringComparison.Ordinal)..];
    reduced.Should().Contain("animation", "each moving animation has an instant or fade version");
  }

  private static string UiSource()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Join(dir.FullName, "Hoss.sln")))
        return Path.Join(dir.FullName, "src", "Hoss.Ui");
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
