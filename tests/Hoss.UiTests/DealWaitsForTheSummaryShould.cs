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
/// The next deal takes a summary that has not opened yet away from all four players, so the dealer's DEAL waits for it
/// (issue 515), and never longer: a dealer always has a way to deal. The first deal of a game is GameShould's and
/// PairingRevealShould's.
/// </summary>
public sealed class DealWaitsForTheSummaryShould : UiTest
{
  private const int Ana = 1;

  private static readonly TimeSpan TrickGone = CardMotion.For(HossThemes.All[0].Palette).LastTakenTrick;

  private IRenderedComponent<Game> Open(GameResponse game)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be(game.Stage.ToString()));
    return cut;
  }

  /// <summary>The next view, and the page showing it.</summary>
  private async Task PushAsync(IRenderedComponent<Game> cut, GameResponse next)
  {
    Api.Game = next;
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be(next.Stage.ToString()));
  }

  private static bool DealIsOff(IRenderedComponent<Game> cut) => cut.Find("[data-testid=deal]").HasAttribute("disabled");

  /// <summary>Ana's Four made on the last trick; she deals next.</summary>
  private static GameResponse FourMadeOnTheLastTrick() =>
    Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5, northSouth: 23, eastWest: 24, dealer: 0) with
    {
      LastTrick = new TrickView(1, [new(1, Card.Parse("KC")), new(2, Card.Parse("9C")), new(3, Card.Parse("10C")), new(0, Card.Parse("AC"))], WonBy: 0),
    };

  /// <summary>Ana went Hoss alone (Cy sits out) and took all six; she deals next.</summary>
  private static GameResponse HossMadeOnTheLastTrick() =>
    Scored(bidder: 0, bid: Bid.Hoss, taken: 6, points: 12, lone: 0, northSouth: 30, eastWest: 24, dealer: 0) with
    {
      LastTrick = new TrickView(1, [new(1, Card.Parse("KC")), new(3, Card.Parse("10C")), new(0, Card.Parse("AC"))], WonBy: 0),
    };

  [Fact]
  public async Task WaitWhileTheLastTrickGoesToItsWinner()
  {
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, FourMadeOnTheLastTrick());

    cut.FindAll("[data-testid=hand-summary]").Should().BeEmpty("the last trick is still going to Ana");
    DealIsOff(cut).Should().BeTrue("a deal now would take the summary away from everyone");

    await cut.InvokeAsync(() => Clock.Advance(TrickGone));

    cut.WaitForElement("[data-testid=hand-summary]");
    DealIsOff(cut).Should().BeFalse("the summary is up");
  }

  [Fact]
  public async Task WaitWhileABigWinCelebrates()
  {
    var play = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-celebrate.js").SetupVoid("play", _ => true);
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, HossMadeOnTheLastTrick());

    await cut.InvokeAsync(() => Clock.Advance(TrickGone));

    cut.WaitForElement("[data-testid=celebration]");
    DealIsOff(cut).Should().BeTrue("the summary opens after the celebration");

    await cut.InvokeAsync(() => play.SetVoidResult());

    cut.WaitForElement("[data-testid=hand-summary]");
    DealIsOff(cut).Should().BeFalse("the summary is up");
  }

  [Fact]
  public async Task ComeOnAfterTheScoredHandIsReadAgainMeanwhile()
  {
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, FourMadeOnTheLastTrick());

    await PushAsync(cut, FourMadeOnTheLastTrick());
    await cut.InvokeAsync(() => Clock.Advance(TrickGone));

    cut.WaitForElement("[data-testid=hand-summary]");
    DealIsOff(cut).Should().BeFalse("a second read starts no second wait");
  }

  [Fact]
  public void NotWaitOnATableOpenedAfterTheHandWasScored()
  {
    var cut = Open(FourMadeOnTheLastTrick());

    cut.Find("[data-testid=hand-summary]").Should().NotBeNull("a page that never saw the last trick has nothing to wait for");
    DealIsOff(cut).Should().BeFalse();
  }

  /// <summary>NEXT HAND closes the summary, then deals. When that deal is refused, DEAL is the dealer's way on.</summary>
  [Fact]
  public async Task NotWaitOnceTheDealerHasClosedTheSummary()
  {
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, FourMadeOnTheLastTrick());
    await cut.InvokeAsync(() => Clock.Advance(TrickGone));
    cut.WaitForElement("[data-testid=hand-summary]");
    await cut.InvokeAsync(() => Clock.Advance(HandSummaryModal.CoolDown));
    cut.WaitForAssertion(() => cut.Find("[data-testid=next-hand]").HasAttribute("disabled").Should().BeFalse());

    cut.Find("[data-testid=next-hand]").Click();

    cut.WaitForAssertion(() => DealIsOff(cut).Should().BeFalse());
    cut.FindAll("[data-testid=hand-summary]").Should().BeEmpty();
  }
}
