using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.Ui.Text;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The bidding waits for the deal (#352, the owner: "bidding should not start until the cards are dealt and a small cool
/// off period"): after a new hand is dealt, no bid card, no bid pad and no YOUR BID until the dealt cards have landed
/// and the table has rested <see cref="StageTiming.BiddingCoolOff"/>. A bid that arrives meanwhile is shown then.
/// The waits are the theme's own tokens (<see cref="StageTiming.DealSettled"/>), never a number here.
/// </summary>
public sealed class BiddingAfterTheDealShould : UiTest
{
  private StageTiming Timing => StageTiming.For(Services.GetRequiredService<ThemeService>().Current);

  private IRenderedComponent<Game> Open(GameResponse game)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId=1");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  private async Task PushAsync(IRenderedComponent<Game> cut, GameResponse next)
  {
    Api.Game = next;
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
  }

  private Task AdvanceAsync(IRenderedComponent<Game> cut, TimeSpan by) => cut.InvokeAsync(() => Clock.Advance(by));

  /// <summary>Hand 9 scored; Dee (seat 3) is to deal hand 10 (no pairing reveal: the game is well under way).</summary>
  private static GameResponse BeforeTheDeal(int dealer) => Dealt(GameStage.ReadyToDeal, dealer) with { HandNumber = 9 };

  /// <summary>Hand 10 just dealt by <paramref name="dealer"/>, six cards each, with the bids so far.</summary>
  private static GameResponse JustDealt(int dealer, int current, params (int Seat, Bid Bid)[] bids) =>
    Bidding(dealer, current, bids) with { HandNumber = 10, Players = [.. Four.Select(p => p with { Cards = 6 })] };

  private static string StatusOf(IRenderedComponent<Game> cut) => cut.Find("[data-testid=status]").TextContent;

  [Fact]
  public async Task HoldTheBidPadAndYourBidUntilTheDealHasLandedAndCooledOff()
  {
    var cut = Open(BeforeTheDeal(dealer: 3));

    // Dee deals; Ana (seat 0, on her left) bids first.
    await PushAsync(cut, JustDealt(dealer: 3, current: 0));

    cut.FindAll("[data-testid=bid-pad]").Should().BeEmpty("nobody bids while the cards are still landing");
    StatusOf(cut).Should().Be(Words.English.Table.DealingCards);
    cut.Find("[data-testid=status]").ClassList.Should().NotContain("your-move");

    await AdvanceAsync(cut, Timing.DealSettled(reducedMotion: false) - TimeSpan.FromMilliseconds(1));
    cut.FindAll("[data-testid=bid-pad]").Should().BeEmpty("the table rests a moment after the last card lands");

    await AdvanceAsync(cut, TimeSpan.FromMilliseconds(1));
    cut.WaitForAssertion(() => cut.Find("[data-testid=bid-pad]"));
    cut.Find("[data-testid=status]").ClassList.Should().Contain("your-move");
  }

  [Fact]
  public async Task RingTheFirstBiddersSeatOnlyOnceTheDealHasSettled()
  {
    var cut = Open(BeforeTheDeal(dealer: 2));

    // Cy deals; Dee (seat 3) bids first: her badge gets the turn ring once the bidding comes in, not during the deal.
    await PushAsync(cut, JustDealt(dealer: 2, current: 3));
    cut.Find("[data-testid=seat-badge-3]").ClassList.Should().NotContain("turn");

    await AdvanceAsync(cut, Timing.DealSettled(reducedMotion: false));
    cut.WaitForAssertion(() => cut.Find("[data-testid=seat-badge-3]").ClassList.Should().Contain("turn"));
  }

  [Fact]
  public void WaitAboutASecondAfterTheLastCardLands() =>
    StageTiming.BiddingCoolOff.Should().Be(TimeSpan.FromSeconds(1));

  [Fact]
  public void SettleTheDealAfterTheLastCardLandsAndTheCoolOff() =>
    Timing.DealSettled(reducedMotion: false).Should().Be(Timing.Dealt + StageTiming.BiddingCoolOff);

  [Fact]
  public void SettleAQuickFadeOfADealUnderReducedMotion() =>
    Timing.DealSettled(reducedMotion: true).Should().Be(Timing.Quick + StageTiming.BiddingCoolOff);

  [Fact]
  public async Task ShowABidMadeDuringTheDealOnlyOnceTheDealHasSettled()
  {
    var cut = Open(BeforeTheDeal(dealer: 2));
    // Cy deals; Dee (seat 3, Ana's right) bids first, and passes 500 ms into the deal.
    await PushAsync(cut, JustDealt(dealer: 2, current: 3));
    var early = TimeSpan.FromMilliseconds(500);
    await AdvanceAsync(cut, early);

    await PushAsync(cut, JustDealt(dealer: 2, current: 0, (3, Bid.Pass)));

    cut.FindAll("[data-testid=bid-cards]").Should().BeEmpty("a bid never lands on a felt still being dealt");
    cut.FindAll("[data-testid=bid-pad]").Should().BeEmpty();

    await AdvanceAsync(cut, Timing.DealSettled(reducedMotion: false) - early);
    cut.WaitForAssertion(() => cut.Find("[data-testid=bid-pad]"));
    cut.Find("[data-testid=bid-right] .card-motion").GetAttribute("data-arrive-from").Should().Be("right", "the held bid lands now, from Dee's side");
  }

  [Fact]
  public async Task HoldTheBiddingOnlyForAQuickFadeUnderReducedMotion()
  {
    JSInterop.Setup<bool>("hossMotion.reduced").SetResult(true);
    var cut = Open(BeforeTheDeal(dealer: 3));

    await PushAsync(cut, JustDealt(dealer: 3, current: 0));
    cut.FindAll("[data-testid=bid-pad]").Should().BeEmpty();

    await AdvanceAsync(cut, Timing.DealSettled(reducedMotion: true));
    cut.WaitForAssertion(() => cut.Find("[data-testid=bid-pad]"));
  }

  [Fact]
  public void NotHoldTheBiddingOfATableOpenedMidBidding()
  {
    var cut = Open(JustDealt(dealer: 3, current: 0));

    cut.Find("[data-testid=bid-pad]");
  }

  [Fact]
  public async Task HoldTheBiddingAfterThePairingRevealUntilTheReleasedDealHasSettled()
  {
    Session.MarkJustStarted(Code);
    // Ann's first game: Dee (a bot) dealt as the table opened; Ana bids first.
    var cut = Open(Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "JD", "AH", "KS", "10S", "9C") with
    {
      Players = [.. Four.Select(p => p with { Cards = 6 })],
    });
    cut.WaitForAssertion(() => cut.Find("[data-testid=pairing-reveal]"));

    await AdvanceAsync(cut, PairingRevealRule.FallbackDuration);
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=pairing-reveal]").Should().BeEmpty());
    cut.FindAll("[data-testid=bid-pad]").Should().BeEmpty("the deal the reveal held back is landing now");
    StatusOf(cut).Should().Be(Words.English.Table.DealingCards);

    await AdvanceAsync(cut, Timing.DealSettled(reducedMotion: false));
    cut.WaitForAssertion(() => cut.Find("[data-testid=bid-pad]"));
  }

  [Fact]
  public async Task LandTheBidsMadeDuringTheDealInTheOrderTheyWereMade()
  {
    var cut = Open(BeforeTheDeal(dealer: 1));
    // Ben deals; Cy (seat 2, across) and then Dee (seat 3, Ana's right) pass while the cards are still landing.
    await PushAsync(cut, JustDealt(dealer: 1, current: 2));
    await PushAsync(cut, JustDealt(dealer: 1, current: 3, (2, Bid.Pass)));
    await PushAsync(cut, JustDealt(dealer: 1, current: 0, (2, Bid.Pass), (3, Bid.Pass)));

    await AdvanceAsync(cut, Timing.DealSettled(reducedMotion: false));

    cut.WaitForAssertion(() => cut.Find("[data-testid=bid-pad]"));
    var stagger = Timing.Cards.Stagger;
    cut.Find("[data-testid=bid-top] .card-motion").GetAttribute("style").Should().BeNull("Cy's pass lands first");
    cut.Find("[data-testid=bid-right] .card-motion").GetAttribute("style")
      .Should().Be($"--arrive-delay: {(long)stagger.TotalMilliseconds}ms", "Dee's pass lands a stagger later");
  }

  [Fact]
  public async Task OpenTheBiddingWhenItsTimerFiresAHairEarly()
  {
    // A real timer may fire a little before the wall clock reads its due time (seen under reduced motion: the bidding
    // then stayed held until the next push).
    Services.AddSingleton<TimeProvider>(new EarlyTimers(Clock));
    var cut = Open(BeforeTheDeal(dealer: 3));
    await PushAsync(cut, JustDealt(dealer: 3, current: 0));

    await AdvanceAsync(cut, Timing.DealSettled(reducedMotion: false) - EarlyTimers.Early);

    cut.WaitForAssertion(() => cut.Find("[data-testid=bid-pad]"));
  }

  /// <summary>The test clock, but every timer fires <see cref="Early"/> before its due time.</summary>
  private sealed class EarlyTimers(FakeClock clock) : TimeProvider
  {
    public static readonly TimeSpan Early = TimeSpan.FromMilliseconds(2);

    public override DateTimeOffset GetUtcNow() => clock.GetUtcNow();

    public override TimeZoneInfo LocalTimeZone => clock.LocalTimeZone;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
      clock.CreateTimer(callback, state, dueTime > Early ? dueTime - Early : dueTime, period);
  }
}
