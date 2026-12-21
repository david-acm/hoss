using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// A stage change plays in order: what leaves the felt (the bids gathered to the winner, the deal, the partner's
/// card crossing) finishes before the next stage's scene, its action and the trump mark come in (each waits,
/// <c>--enter-delay</c>); and a motion plays once per real change, never again for a later read of the table.
/// The delays are the theme's own tokens (<see cref="CardMotion"/>, <see cref="HossMotion"/>), never a number here.
/// </summary>
public sealed class StageTransitionsInSequenceShould : UiTest
{
  private const int Ana = 1;
  private const int Ben = 2;

  private HossTheme Theme => Services.GetRequiredService<ThemeService>().Current;

  private CardMotion Cards => CardMotion.For(Theme.Palette);

  private TimeSpan Token(string token) => CardMotion.Ms(token);

  private IRenderedComponent<Game> Open(GameResponse game, int playerId = Ana)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  private async Task PushAsync(IRenderedComponent<Game> cut, GameResponse next)
  {
    Api.Game = next;
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
  }

  private static string Waits(TimeSpan delay) => $"--enter-delay: {(long)delay.TotalMilliseconds}ms";

  private static GameResponse DeeToBidLast() => Bidding(dealer: 3, current: 3, (0, Bid.Four), (1, Bid.Pass), (2, Bid.Pass));

  /// <summary>Dee passes last: Ana won the bid with 4 and names trump.</summary>
  private static GameResponse AnaNamesTrump() =>
    Bidding(dealer: 3, current: 0, (0, Bid.Four), (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Pass)) with
    {
      Stage = GameStage.SelectingTrump,
      WinningBid = new BidView(1, 0, Bid.Four),
    };

  [Fact]
  public async Task BringTheTrumpScreenInOnlyOnceTheBidsAreGatheredToTheWinner()
  {
    var cut = Open(DeeToBidLast());

    await PushAsync(cut, AnaNamesTrump());

    // Dee's pass lands, the bids are held a moment, then gathered to Ana: only then does the trump picker come in.
    var gathered = Cards.Play + Cards.Hold + Cards.Collect;
    cut.Find(".felt .scene").GetAttribute("style").Should().Be(Waits(gathered));
    cut.Find(".actions").GetAttribute("style").Should().Be(Waits(gathered));
  }

  [Fact]
  public async Task KeepTheWaitAsItWasWhenTheSameTableIsReadAgain()
  {
    var cut = Open(DeeToBidLast());
    await PushAsync(cut, AnaNamesTrump());
    var style = cut.Find(".felt .scene").GetAttribute("style");

    await cut.InvokeAsync(() => Clock.Advance(TimeSpan.FromMilliseconds(300)));
    await PushAsync(cut, AnaNamesTrump());

    cut.Find(".felt .scene").GetAttribute("style").Should().Be(style, "a running entrance never changes its timing");
  }

  [Fact]
  public async Task LetTrumpNamedWhileTheBidsAreStillGoingWaitForThemToGo()
  {
    var cut = Open(DeeToBidLast());
    await PushAsync(cut, AnaNamesTrump());

    var soon = TimeSpan.FromMilliseconds(500);
    await cut.InvokeAsync(() => Clock.Advance(soon));
    await PushAsync(cut, Playing(["AH", "JH", "JD", "KS", "10S", "9C"], current: 0, leader: 0, plays: []) with
    {
      Bids = AnaNamesTrump().Bids,
      LastTrick = null,
      TricksTaken = new TricksView(0, 0),
    });

    var left = Cards.Play + Cards.Hold + Cards.Collect - soon;
    cut.Find(".felt .scene").GetAttribute("data-scene").Should().Be("Playing");
    cut.Find(".felt .scene").GetAttribute("style").Should().Be(Waits(left));
    cut.Find("[data-testid=trump-mark]").GetAttribute("style").Should().Be(Waits(left), "the trump is pressed into a clear felt");
  }

  [Fact]
  public async Task BringTheBiddingInOnlyOnceTheDealHasLandedAndTheTableHasRested()
  {
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 3) with { HandNumber = 9 });

    await PushAsync(cut, Bidding(dealer: 3, current: 0) with { HandNumber = 10, Players = [.. Four.Select(p => p with { Cards = 6 })] });

    // 24 cards, one a deal step after the other; the last lands a flight later; then the table rests (#352).
    var dealt = Token(Theme.Motion.DealStep) * (Seat.Count * TableView.TricksPerHand - 1) + Token(Theme.Motion.Deal);
    StageTiming.For(Theme).DealSettled(reducedMotion: false).Should().Be(dealt + StageTiming.BiddingCoolOff);
    cut.FindAll("[data-testid=bidding]").Should().BeEmpty("the bidding is held while the cards land");

    await cut.InvokeAsync(() => Clock.Advance(dealt + StageTiming.BiddingCoolOff));

    // It comes in then, at once: the wait is over, so no --enter-delay is left on it.
    cut.WaitForAssertion(() => cut.Find("[data-testid=bidding]"));
    cut.Find(".felt .scene").GetAttribute("data-enter").Should().Be("true");
    cut.Find(".felt .scene").GetAttribute("style").Should().BeNull();
    cut.Find(".actions").GetAttribute("data-enter").Should().Be("true");
    cut.Find(".actions").GetAttribute("style").Should().BeNull();
  }

  [Fact]
  public async Task StartPlayOnlyOnceThePartnersCardHasCrossedTheTable()
  {
    var cut = Open(HossSwap(["9C", "10C"], new PartnerAsk(PartnerCardRequest.BestOf, Suit.Spades)), Ben);

    await PushAsync(cut, SwapDone(["9C", "10C"], received: null, current: 0));

    // The card crosses for Move × 1.4 (PlayingCard.razor.css, card-handover).
    cut.Find("[data-testid=handover]").Should().NotBeNull();
    cut.Find(".felt .scene").GetAttribute("style").Should().Be(Waits(Token(Theme.Motion.Move) * 1.4));
  }

  [Fact]
  public async Task NotWaitWhenNothingIsLeavingTheFelt()
  {
    var cut = Open(AnaNamesTrump());

    await PushAsync(cut, HossSwap(["AH", "JH", "JD", "KS", "10S", "9C"]));

    cut.Find(".felt .scene").GetAttribute("style").Should().BeNull();
    cut.Find(".actions").GetAttribute("style").Should().BeNull();
  }

  [Fact]
  public async Task KeepThePartnersCardLandingWhenTheSameTableIsReadAgainMidWay()
  {
    var cut = Open(HossSwap(["AS", "KS", "QS", "JC", "10H"], new PartnerAsk(PartnerCardRequest.BestOf, Suit.Spades)));
    await PushAsync(cut, SwapDone(["AS", "KS", "QS", "JS", "JC", "10H"], received: "JS", current: 0));

    await PushAsync(cut, SwapDone(["AS", "KS", "QS", "JS", "JC", "10H"], received: "JS", current: 0));

    cut.Find("[data-testid=hand] [data-testid=card-JS]").GetAttribute("data-motion").Should().Be("received");
  }

  [Fact]
  public async Task LandThePartnersCardOnceAndNotAgainWhenTheTurnComesBack()
  {
    var cut = Open(HossSwap(["AS", "KS", "QS", "JC", "10H"], new PartnerAsk(PartnerCardRequest.BestOf, Suit.Spades)));
    await PushAsync(cut, SwapDone(["AS", "KS", "QS", "JS", "JC", "10H"], received: "JS", current: 0));
    cut.Find("[data-testid=hand] [data-testid=card-JS]").GetAttribute("data-motion").Should().Be("received");

    // The card has landed; Ana leads, the trick goes round and the lead comes back to her. Her cards are drawn afresh
    // (they take taps again), and the one she received must not fly in a second time.
    await cut.InvokeAsync(() => Clock.Advance(TimeSpan.FromSeconds(3)));
    await PushAsync(cut, SwapDone(["KS", "QS", "JS", "JC", "10H"], received: "JS", current: 1) with
    {
      CurrentTrick = new TrickView(0, [new PlayView(0, Card.Parse("AS"))], WonBy: null),
    });
    await PushAsync(cut, SwapDone(["KS", "QS", "JS", "JC", "10H"], received: "JS", current: 0) with
    {
      LastTrick = new TrickView(0, [new(0, Card.Parse("AS")), new(1, Card.Parse("9S")), new(3, Card.Parse("10S"))], WonBy: 0),
      TricksTaken = new TricksView(1, 0),
    });

    cut.FindAll("[data-testid=hand] [data-motion]").Should().BeEmpty();
  }

  /// <summary>The swap is done and play is open: Ana (seat 0) plays alone with spades trump, Cy (seat 2) sits out.</summary>
  private static GameResponse SwapDone(string[] hand, string? received, int current) =>
    Playing(hand, current, leader: 0, plays: [], trump: Suit.Spades) with
    {
      HandNumber = 4,
      LoneSeat = 0, SittingOut = 2, LastTrick = null, TricksTaken = new TricksView(0, 0),
      ReceivedCard = received is null ? null : Card.Parse(received),
      Bids = [new(1, 0, Bid.Hoss)], WinningBid = new BidView(1, 0, Bid.Hoss),
    };
}
