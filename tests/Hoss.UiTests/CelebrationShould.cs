using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The special celebrations on the table: a big win plays one over the felt once the hand's last trick has gone, and the
/// hand summary opens after it (hoss-celebrate.js says when it is over: its time, or a tap); winning the game plays one
/// on the game-won screen. They follow the Reactions switch. Which one is CelebrationsShould's.
/// </summary>
public sealed class CelebrationShould : UiTest
{
  private const int Ana = 1;
  private const string Module = "./_content/Hoss.Ui/hoss-celebrate.js";

  private static readonly TimeSpan TrickGone = CardMotion.For(HossThemes.All[0].Palette).LastTakenTrick;

  private IRenderedComponent<Game> Open(GameResponse game)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game]"));
    return cut;
  }

  private async Task PushAsync(IRenderedComponent<Game> cut, GameResponse next)
  {
    Api.Game = next;
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
  }

  private BunitJSModuleInterop Celebrate(bool finish = false)
  {
    var module = JSInterop.SetupModule(Module);
    var play = module.SetupVoid("play", _ => true);
    if (finish)
      play.SetVoidResult();
    return module;
  }

  /// <summary>Ana went Hoss alone (Cy sits out) and her A♣ takes the sixth trick: all six.</summary>
  private static GameResponse HossMadeOnTheLastTrick() =>
    Scored(bidder: 0, bid: Bid.Hoss, taken: 6, points: 12, lone: 0, northSouth: 30, eastWest: 24) with
    {
      LastTrick = new TrickView(1, [new(1, Card.Parse("KC")), new(3, Card.Parse("10C")), new(0, Card.Parse("AC"))], WonBy: 0),
    };

  /// <summary>Ana's Four made on the last trick, the score still behind: an ordinary hand.</summary>
  private static GameResponse FourMadeOnTheLastTrick() =>
    Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5, northSouth: 23, eastWest: 24) with
    {
      LastTrick = new TrickView(1, [new(1, Card.Parse("KC")), new(2, Card.Parse("9C")), new(3, Card.Parse("10C")), new(0, Card.Parse("AC"))], WonBy: 0),
    };

  [Fact]
  public async Task PlayOneOverTheFeltOnceTheLastTrickHasGone()
  {
    var module = Celebrate();
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, HossMadeOnTheLastTrick());
    cut.FindAll("[data-testid=celebration]").Should().BeEmpty("the last trick is still going to Ana");
    await cut.InvokeAsync(() => Clock.Advance(TrickGone));

    var layer = cut.WaitForElement("[data-testid=table] [data-testid=celebration]");
    Celebrations.BigWins.Should().Contain(layer.GetAttribute("data-celebration"));
    layer.GetAttribute("data-label").Should().Be("HOSS!");
    cut.WaitForAssertion(() => module.VerifyInvoke("play").Arguments[1].Should().Be(layer.GetAttribute("data-celebration")));
    cut.FindAll("[data-testid=hand-summary]").Should().BeEmpty("the summary opens after the celebration");
  }

  /// <summary>A deal that comes in before the summary could open (a bot dealer, a slow screen) leaves it unopened: it never opens over the new hand.</summary>
  [Fact]
  public async Task NotOpenASummaryTheNextDealOvertook()
  {
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, FourMadeOnTheLastTrick());

    await PushAsync(cut, Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "KS") with { HandNumber = 10 });
    await cut.InvokeAsync(() => Clock.Advance(TrickGone));

    cut.FindAll("[data-testid=hand-summary]").Should().BeEmpty();
    cut.Find("[data-testid=game]").GetAttribute("data-summary").Should().BeNull();
  }

  /// <summary>A big win's celebration still plays to its end when the next deal overtakes it; only the summary is dropped.</summary>
  [Fact]
  public async Task FinishACelebrationTheNextDealOvertook()
  {
    var module = Celebrate();
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, HossMadeOnTheLastTrick());
    await cut.InvokeAsync(() => Clock.Advance(TrickGone));
    cut.WaitForElement("[data-testid=celebration]");

    await PushAsync(cut, Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "KS") with { HandNumber = 10 });

    cut.FindAll("[data-testid=celebration]").Should().ContainSingle("the deal does not cut it short");
    module.Invocations["play"].Should().ContainSingle("nothing replays");
  }

  /// <summary>Hand 10, dealt before hand 9's last trick has gone; then Ben goes Hoss, which Cy answers with a shout.</summary>
  private static GameResponse NextDeal() => Dealt(GameStage.Bidding, dealer: 3, current: 1, "JH", "KS") with { HandNumber = 10 };

  private static GameResponse BenGoesHoss() => NextDeal() with { CurrentSeat = 2, Bids = [new(2, 1, Bid.Hoss)] };

  /// <summary>A big win still celebrates when the next deal comes in before its last trick has gone; only the summary is dropped.</summary>
  [Fact]
  public async Task CelebrateABigWinTheNextDealOvertook()
  {
    var module = JSInterop.SetupModule(Module);
    var play = module.SetupVoid("play", _ => true);
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, HossMadeOnTheLastTrick());
    await PushAsync(cut, NextDeal());

    await cut.InvokeAsync(() => Clock.Advance(TrickGone));

    cut.WaitForElement("[data-testid=table] [data-testid=celebration]");
    await cut.InvokeAsync(() => play.SetVoidResult());
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=celebration]").Should().BeEmpty());
    cut.FindAll("[data-testid=hand-summary]").Should().BeEmpty("the next hand is under way");
    await PushAsync(cut, BenGoesHoss());
    cut.WaitForElement("[data-testid=reaction][data-kind=HossCalled]");
  }

  /// <summary>A catch-up never celebrates: back at the table hands later (the app was away), the old win stays quiet.</summary>
  [Fact]
  public async Task NotCelebrateOverAMuchLaterHand()
  {
    Celebrate();
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, HossMadeOnTheLastTrick());
    var later = AnasTurnToFollowSpades() with { HandNumber = 12 };
    await PushAsync(cut, later);

    await cut.InvokeAsync(() => Clock.Advance(TrickGone));
    await PushAsync(cut, later with { LastTrick = null });

    cut.FindAll("[data-testid=celebration]").Should().BeEmpty();
  }

  /// <summary>The game ended meanwhile: the old win lets go of the shouts, so the won game gets its own.</summary>
  [Fact]
  public async Task LeaveTheLastShoutToAGameWonMeanwhile()
  {
    Celebrate();
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, HossMadeOnTheLastTrick());
    await PushAsync(cut, Won());

    await cut.InvokeAsync(() => Clock.Advance(TrickGone));

    cut.WaitForElement("[data-testid=reaction][data-kind=GameWon]");
  }

  /// <summary>A shout of the new hand while the old win still celebrates over it waits for its end, then comes.</summary>
  [Fact]
  public async Task HoldTheNextHandsShoutUntilTheCelebrationIsOver()
  {
    var module = JSInterop.SetupModule(Module);
    var play = module.SetupVoid("play", _ => true);
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, HossMadeOnTheLastTrick());
    await PushAsync(cut, NextDeal());
    await cut.InvokeAsync(() => Clock.Advance(TrickGone));
    cut.WaitForElement("[data-testid=celebration]");

    await PushAsync(cut, BenGoesHoss());
    cut.FindAll("[data-testid=reaction]").Should().BeEmpty("the celebration has the floor");
    await cut.InvokeAsync(() => play.SetVoidResult());

    cut.WaitForElement("[data-testid=reaction][data-kind=HossCalled]");
  }

  /// <summary>The next hand's shouts come at once: nothing is left to wait for once the deal has overtaken the summary.</summary>
  [Fact]
  public async Task ShoutAtOnceInAHandThatOvertookTheSummary()
  {
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, FourMadeOnTheLastTrick());
    await PushAsync(cut, NextDeal());

    await PushAsync(cut, BenGoesHoss());

    cut.WaitForElement("[data-testid=reaction][data-kind=HossCalled]");
  }

  [Fact]
  public async Task OpenTheSummaryOnceTheCelebrationIsOver()
  {
    var module = JSInterop.SetupModule(Module);
    var play = module.SetupVoid("play", _ => true);
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, HossMadeOnTheLastTrick());
    await cut.InvokeAsync(() => Clock.Advance(TrickGone));
    cut.WaitForElement("[data-testid=celebration]");

    await cut.InvokeAsync(() => play.SetVoidResult());

    cut.WaitForElement("[data-testid=hand-summary]");
    cut.FindAll("[data-testid=celebration]").Should().BeEmpty();
  }

  [Fact]
  public async Task HoldTheShoutUntilTheSummaryOpens()
  {
    var module = JSInterop.SetupModule(Module);
    var play = module.SetupVoid("play", _ => true);
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, HossMadeOnTheLastTrick());
    await cut.InvokeAsync(() => Clock.Advance(TrickGone));
    cut.WaitForElement("[data-testid=celebration]");

    cut.FindAll("[data-testid=reaction]").Should().BeEmpty("the seal has the floor");
    await cut.InvokeAsync(() => play.SetVoidResult());

    cut.WaitForElement("[data-testid=hand-summary]");
    cut.WaitForElement("[data-testid=reaction]");
  }

  [Fact]
  public async Task StayOffWithReactionsOff()
  {
    Celebrate();
    Settings.SetReactions(false);
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, HossMadeOnTheLastTrick());
    await cut.InvokeAsync(() => Clock.Advance(TrickGone));

    cut.WaitForElement("[data-testid=hand-summary]");
    cut.FindAll("[data-testid=celebration]").Should().BeEmpty();
  }

  [Fact]
  public async Task KeepAnOrdinaryHandPlain()
  {
    Celebrate();
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, FourMadeOnTheLastTrick());
    await cut.InvokeAsync(() => Clock.Advance(TrickGone));

    cut.WaitForElement("[data-testid=hand-summary]");
    cut.FindAll("[data-testid=celebration]").Should().BeEmpty();
  }

  [Fact]
  public async Task SkipAHandThatEndedOutOfSight()
  {
    Celebrate();
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, HossMadeOnTheLastTrick() with { LastTrick = null });

    cut.WaitForElement("[data-testid=hand-summary]");
    cut.FindAll("[data-testid=celebration]").Should().BeEmpty("a catch-up stays quiet");
  }

  [Fact]
  public async Task PlayAGameCelebrationOnTheGameWonScreen()
  {
    var module = Celebrate(finish: true);
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, Won());

    var layer = cut.WaitForElement("[data-testid=game-won] [data-testid=game-celebration]");
    Celebrations.GameWins.Should().Contain(layer.GetAttribute("data-celebration"));
    cut.WaitForAssertion(() => module.VerifyInvoke("play"));
  }

  [Fact]
  public async Task NeverCelebrateLosingTheGame()
  {
    Celebrate(finish: true);
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, Won(Team.EastWest));

    cut.WaitForElement("[data-testid=game-won]");
    cut.FindAll("[data-testid=game-celebration]").Should().BeEmpty();
  }

  [Fact]
  public void StayStillOnAGameAlreadyWon()
  {
    Celebrate(finish: true);

    var cut = Open(Won());

    cut.WaitForElement("[data-testid=game-won]");
    cut.FindAll("[data-testid=game-celebration]").Should().BeEmpty();
  }
}
