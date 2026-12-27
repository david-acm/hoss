using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Components;

/// <summary>
/// A hand that ends in front of the player: the last trick is collected to its winner first (card motion), then
/// the summary opens and the table's shout bursts out over it, not while the cards are still on the felt.
/// </summary>
public sealed class ReactionsAfterTheLastTrickShould : UiTest
{
  private const int Ana = 1;

  private IRenderedComponent<Game> Open(GameResponse game)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  private async Task PushAsync(IRenderedComponent<Game> cut, GameResponse next)
  {
    Api.Game = next;
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
  }

  /// <summary>Ana's Four is set on the last trick, which Dee takes.</summary>
  private static GameResponse SetOnTheLastTrick() =>
    Scored(bidder: 0, bid: Bid.Four, taken: 3, points: -4, northSouth: 14, eastWest: 24) with
    {
      LastTrick = new TrickView(1, [new(1, Card.Parse("QS")), new(2, Card.Parse("9S")), new(3, Card.Parse("AS")), new(0, Card.Parse("KS"))], WonBy: 3),
    };

  [Fact]
  public async Task HoldTheHandsShoutUntilTheLastTrickHasGone()
  {
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, SetOnTheLastTrick());

    cut.FindAll("[data-testid=reaction]").Should().BeEmpty("the last trick is still going to Dee");
    await cut.InvokeAsync(() => Clock.Advance(Hoss.Ui.Table.CardMotion.For(Hoss.Ui.Theme.HossThemes.Default.Palette).LastTakenTrick));

    cut.WaitForElement("[data-testid=hand-summary]");
    cut.WaitForElement("[data-testid=reaction][data-kind=Set]");
  }

  [Fact]
  public async Task ShoutAtOnceWhenTheHandEndedOutOfSight()
  {
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, SetOnTheLastTrick() with { LastTrick = null });

    cut.WaitForElement("[data-testid=reaction][data-kind=Set]");
  }

  /// <summary>
  /// The next deal and its first bids came before the last trick had gone: the old hand's shout, still waiting, is
  /// dropped, so it never wipes the newer one off the table.
  /// </summary>
  [Fact]
  public async Task DropTheOldHandsShoutOnceTheNextHandHasShouted()
  {
    var lastTrick = Hoss.Ui.Table.CardMotion.For(Hoss.Ui.Theme.HossThemes.Default.Palette).LastTakenTrick;
    var aMoment = TimeSpan.FromMilliseconds(500);
    var cut = Open(AnasTurnToFollowSpades());
    await PushAsync(cut, SetOnTheLastTrick());
    var deal = Dealt(GameStage.Bidding, dealer: 3, current: 1, "JH", "KS") with { HandNumber = 10 };
    await PushAsync(cut, deal);
    await cut.InvokeAsync(() => Clock.Advance(lastTrick - aMoment));
    await PushAsync(cut, deal with { CurrentSeat = 2, Bids = [new(2, 1, Bid.Hoss)] });
    cut.WaitForElement("[data-testid=reaction][data-kind=HossCalled]");

    await cut.InvokeAsync(() => Clock.Advance(aMoment));
    await PushAsync(cut, deal with { CurrentSeat = 3, Bids = [new(2, 1, Bid.Hoss), new(3, 2, Bid.Pass)] });

    cut.FindAll("[data-testid=reaction][data-kind=Set]").Should().BeEmpty("the hand before is over");
    cut.Find("[data-testid=reaction][data-kind=HossCalled]");
  }
}
