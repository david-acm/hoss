using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using Hoss.Ui.Theme;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// The order things happen in on the table, step by step and with no clock but the one these tests hold: what is new waits
/// for what leaves, the bidding for the deal (#352), and the deal for the pairing reveal (#337, #444). What the page draws of
/// it is StageTransitionsInSequenceShould's, BiddingAfterTheDealShould's and PairingRevealShould's.
/// </summary>
public sealed class TableStagingShould
{
  private const int Ana = 1;

  private static readonly StageTiming Timing = StageTiming.For(HossThemes.Default);

  private static readonly TimeSpan Settled = Timing.DealSettled(reducedMotion: false);

  /// <summary>Dee's pass lands, the bids are held a moment, then gathered to Ana.</summary>
  private static readonly TimeSpan Gathered = Timing.Cards.BidsGathered(landing: true);

  private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(1);

  private readonly TableStaging _staging = new();
  private TableView? _shown;
  private DateTimeOffset _now = new(2026, 12, 27, 18, 0, 0, TimeSpan.Zero);

  private static TableView View(GameResponse game, int? playerId = Ana) => TableView.For(game, playerId);

  /// <summary>The page takes the next view of the table.</summary>
  private BiddingWait? See(GameResponse game, bool reducedMotion = false)
  {
    var before = _shown;
    _shown = View(game);
    return _staging.Follow(before, _shown, Timing, reducedMotion, _now);
  }

  private bool BiddingHeld => _staging.BiddingHeld(_shown, _now);

  private bool HandDeals => _staging.HandDeals(_shown, _now);

  private bool BacksDeal => _staging.BacksDeal(_shown, _now);

  private HeldDeal? EndReveal() => _staging.EndReveal(_shown, Timing, reducedMotion: false, _now);

  /// <summary>Hand 9 is over; hand 10 is dealt by <paramref name="dealer"/>, with the bids so far.</summary>
  private static GameResponse BeforeTheDeal(int dealer) => Dealt(GameStage.ReadyToDeal, dealer) with { HandNumber = 9 };

  private static GameResponse JustDealt(int dealer, int current, params (int Seat, Bid Bid)[] bids) =>
    Bidding(dealer, current, bids) with { HandNumber = 10, Players = [.. Four.Select(p => p with { Cards = 6 })] };

  private static GameResponse DeeToBidLast() => Bidding(dealer: 3, current: 3, (0, Bid.Four), (1, Bid.Pass), (2, Bid.Pass));

  /// <summary>Dee passes last: Ana won the bid with 4 and names trump.</summary>
  private static GameResponse AnaNamesTrump() =>
    Bidding(dealer: 3, current: 0, (0, Bid.Four), (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Pass)) with
    {
      Stage = GameStage.SelectingTrump,
      WinningBid = new BidView(1, 0, Bid.Four),
    };

  /// <summary>A game just started, nothing dealt yet: the reveal is due.</summary>
  private static GameResponse FirstTable() =>
    Dealt(GameStage.ReadyToDeal, dealer: 3) with { Players = [.. Four.Select(p => p with { Cards = 0 })] };

  private static GameResponse FirstHand() =>
    Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "JD", "AH", "KS", "10S", "9C") with { Players = [.. Four.Select(p => p with { Cards = 6 })] };

  private static GameResponse FirstHandSwap() => HossSwap(["JH", "JD", "AH", "KS", "10S", "9C"]) with { HandNumber = 1, Scores = new ScoresView(0, 0) };

  private void OpenWithTheReveal()
  {
    See(FirstTable());
    _staging.DecideReveal(_shown!, justStarted: false);
    _staging.RevealShows.Should().BeTrue();
  }

  [Fact]
  public void StartStillOnATableItOpensOn()
  {
    See(JustDealt(dealer: 3, current: 0)).Should().BeNull("nobody saw this deal");

    BiddingHeld.Should().BeFalse();
    HandDeals.Should().BeFalse();
    _staging.Busy(_now).Should().BeFalse();
    _staging.MoveArrived.Should().BeFalse("it was Ana's move already");
  }

  [Fact]
  public void HoldTheBiddingUntilTheDealHasSettled()
  {
    See(BeforeTheDeal(dealer: 3));

    See(JustDealt(dealer: 3, current: 0)).Should().Be(new BiddingWait(10, Settled));

    HandDeals.Should().BeTrue();
    BacksDeal.Should().BeTrue();
    _now += Settled - Tick;
    BiddingHeld.Should().BeTrue("the table rests a moment after the last card lands");
    _staging.Busy(_now).Should().BeTrue();
    _now += Tick;
    BiddingHeld.Should().BeFalse();
    _staging.Busy(_now).Should().BeFalse();
  }

  [Fact]
  public void HoldTheBiddingOnlyForAQuickFadeUnderReducedMotion()
  {
    See(BeforeTheDeal(dealer: 3));

    See(JustDealt(dealer: 3, current: 0), reducedMotion: true).Should().Be(new BiddingWait(10, Timing.DealSettled(reducedMotion: true)));
  }

  [Fact]
  public void NotStartTheWaitAgainForABidMadeDuringTheDeal()
  {
    See(BeforeTheDeal(dealer: 2));
    See(JustDealt(dealer: 2, current: 3));
    _now += Settled / 2;

    See(JustDealt(dealer: 2, current: 0, (3, Bid.Pass))).Should().BeNull();

    BiddingHeld.Should().BeTrue();
    _now += Settled / 2;
    BiddingHeld.Should().BeFalse("the bid did not make the wait longer");
  }

  [Fact]
  public void BringTheBiddingInAtOnceWithTheBidsMadeMeanwhile()
  {
    See(BeforeTheDeal(dealer: 1));
    See(JustDealt(dealer: 1, current: 2));
    See(JustDealt(dealer: 1, current: 3, (2, Bid.Two)));
    See(JustDealt(dealer: 1, current: 0, (2, Bid.Two), (3, Bid.Pass)));
    // A real timer may fire a hair before the clock reads its due time.
    _now += Settled - Tick;

    _staging.OpenBidding(_shown, hand: 10, _now).Should().BeTrue();

    BiddingHeld.Should().BeFalse();
    _staging.Motion.BidsPlaced.Order().Should().Equal(2, 3);
    _staging.Motion.HighBidRaised.Should().BeTrue();
    _staging.Motion.SceneEntered.Should().BeTrue();
    _staging.Motion.ActionEntered.Should().BeTrue();
    _staging.Motion.TurnArrived.Should().Be(0);
    _staging.MoveArrived.Should().BeTrue();
    _staging.SceneWait.Should().Be(TimeSpan.Zero);
    _staging.ActionWait.Should().Be(TimeSpan.Zero);
  }

  [Fact]
  public void NotBringABiddingInThatTheTableHasLeft()
  {
    See(BeforeTheDeal(dealer: 3));
    See(JustDealt(dealer: 3, current: 0));
    var motion = _staging.Motion;

    _staging.OpenBidding(_shown, hand: 9, _now).Should().BeFalse("that is another hand's");
    _staging.OpenBidding(View(AnaNamesTrump() with { HandNumber = 10 }), hand: 10, _now).Should().BeFalse("the bidding is over");
    _staging.OpenBidding(null, hand: 10, _now).Should().BeFalse();

    BiddingHeld.Should().BeTrue();
    _staging.Motion.Should().Be(motion);
  }

  [Fact]
  public void BringTheNextStageInOnceTheBidsAreGathered()
  {
    See(DeeToBidLast());

    See(AnaNamesTrump());

    _staging.SceneWait.Should().Be(Gathered);
    _staging.ActionWait.Should().Be(Gathered);
    _staging.TrumpWait.Should().Be(TimeSpan.Zero, "no trump yet");
    _staging.MoveArrived.Should().BeTrue();
  }

  [Fact]
  public void KeepAWaitAsItWasWhenTheSameTableIsReadAgain()
  {
    See(DeeToBidLast());
    See(AnaNamesTrump());
    _now += TimeSpan.FromMilliseconds(300);

    See(AnaNamesTrump());

    _staging.SceneWait.Should().Be(Gathered, "a running entrance never changes its timing");
    _staging.ActionWait.Should().Be(Gathered);
  }

  [Fact]
  public void LetTrumpWaitForWhatIsLeftOfTheBidsGathering()
  {
    See(DeeToBidLast());
    See(AnaNamesTrump());
    var soon = TimeSpan.FromMilliseconds(500);
    _now += soon;

    See(Playing(["AH", "JH", "JD", "KS", "10S", "9C"], current: 0, leader: 0, plays: []) with { LastTrick = null, TricksTaken = new TricksView(0, 0) });

    _staging.TrumpWait.Should().Be(Gathered - soon);
    _staging.SceneWait.Should().Be(Gathered - soon);
  }

  [Fact]
  public void NotWaitWhenNothingIsLeaving()
  {
    See(AnaNamesTrump() with { HandNumber = 4 });

    See(HossSwap(["AH", "JH", "JD", "KS", "10S", "9C"]));

    _staging.SceneWait.Should().Be(TimeSpan.Zero);
    _staging.ActionWait.Should().Be(TimeSpan.Zero);
  }

  [Fact]
  public void LandThePartnersCardOnlyWhileItPlays()
  {
    var swap = HossSwap(["AS", "KS", "QS", "JC", "10H"], new PartnerAsk(PartnerCardRequest.BestOf, Suit.Spades));
    var given = HossSwap(["AS", "KS", "QS", "JS", "JC", "10H"]) with { Stage = GameStage.Playing, CurrentSeat = 0, ReceivedCard = Card.Parse("JS") };
    See(swap);
    _staging.Received(_now).Should().BeNull();

    See(given);
    _staging.Received(_now).Should().Be(Card.Parse("JS"));
    _now += Timing.Received - Tick;
    See(given with { CurrentSeat = 1 });
    _staging.Received(_now).Should().Be(Card.Parse("JS"), "another change does not cut it short");

    _now += Tick;
    _staging.Received(_now).Should().BeNull("it never lands twice");
  }

  [Fact]
  public void StartStillAgainOnAnotherGame()
  {
    See(DeeToBidLast());
    See(AnaNamesTrump());

    _staging.Follow(before: null, View(AnaNamesTrump() with { GameId = Code + 1 }), Timing, reducedMotion: false, _now).Should().BeNull();

    _staging.SceneWait.Should().Be(TimeSpan.Zero);
    _staging.ActionWait.Should().Be(TimeSpan.Zero);
    _staging.Motion.Should().Be(TableMotion.None);
  }

  [Fact]
  public void ShowTheRevealAtTheStartOfAGameToAPlayerOnly()
  {
    _staging.RevealDecided.Should().BeFalse();
    _staging.DecideReveal(View(FirstTable(), playerId: null), justStarted: true);
    _staging.RevealShows.Should().BeFalse("a watcher has no partner");
    _staging.RevealDecided.Should().BeTrue();

    var midGame = new TableStaging();
    midGame.DecideReveal(View(AnasTurnToFollowSpades()), justStarted: false);
    midGame.RevealShows.Should().BeFalse();

    OpenWithTheReveal();
    BiddingHeld.Should().BeTrue("everything on the table waits for it");
  }

  [Fact]
  public void HoldNothingWhenTheRevealEndsBeforeTheDeal()
  {
    OpenWithTheReveal();

    EndReveal().Should().BeNull();

    _staging.RevealShows.Should().BeFalse();
    BiddingHeld.Should().BeFalse();
    _staging.Busy(_now).Should().BeFalse();
  }

  [Fact]
  public void HoldTheDealWhileTheRevealShowsAndLetItFlyAfter()
  {
    OpenWithTheReveal();
    See(FirstHand());
    HandDeals.Should().BeFalse("the cards wait for the reveal");
    BacksDeal.Should().BeFalse();
    _staging.OpenBidding(_shown, hand: 1, _now + Settled).Should().BeFalse("the reveal is still up");
    _now += 2 * Settled;
    BiddingHeld.Should().BeTrue();

    EndReveal().Should().Be(new HeldDeal(new BiddingWait(1, Settled)));

    HandDeals.Should().BeTrue();
    BacksDeal.Should().BeTrue();
    _staging.Busy(_now).Should().BeTrue();
    BiddingHeld.Should().BeTrue("the bidding waits for the released deal too");
    _now += Settled;
    BiddingHeld.Should().BeFalse();
  }

  [Fact]
  public void LetTheHeldDealFlyInPastTheBiddingToo()
  {
    OpenWithTheReveal();
    See(FirstHand() with { Stage = GameStage.SelectingTrump, CurrentSeat = 1 });

    EndReveal().Should().Be(new HeldDeal(Bidding: null), "a bot's Hoss ended the bidding meanwhile");

    HandDeals.Should().BeTrue();
    BacksDeal.Should().BeTrue();
    BiddingHeld.Should().BeFalse();
    _now += Settled - Tick;
    HandDeals.Should().BeTrue();
    _now += Tick;
    HandDeals.Should().BeFalse("the deal has landed");
    BacksDeal.Should().BeFalse();
  }

  [Fact]
  public void DealTheReleasedCardsIntoYourHandOnlyOnce()
  {
    OpenWithTheReveal();
    See(FirstHand() with { Stage = GameStage.SelectingTrump, CurrentSeat = 0 });
    EndReveal();

    See(FirstHandSwap());
    HandDeals.Should().BeFalse("the swap hand shows the cards still");
    BacksDeal.Should().BeTrue("the seats' backs are not cut off");

    See(FirstHandSwap() with { Stage = GameStage.Playing, CurrentSeat = 0 });
    HandDeals.Should().BeFalse("nor do they fly in again when the hand comes back");
    BacksDeal.Should().BeTrue();
  }
}
