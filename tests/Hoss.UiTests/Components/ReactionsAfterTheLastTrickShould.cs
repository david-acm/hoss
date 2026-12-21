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
    await cut.InvokeAsync(() => Clock.Advance(Hoss.Ui.Table.CardMotion.For(Hoss.Ui.Theme.HossThemes.Default.Palette).TakenTrick));
    await cut.InvokeAsync(() => Clock.Advance(Hoss.Ui.Pages.Game.HandDwell));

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
}
