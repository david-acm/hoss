using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>
/// A wait the page starts: this hand's bidding comes in after <paramref name="For"/>, at <paramref name="At"/>
/// (<see cref="TableStaging.OpenBidding"/>).
/// </summary>
public sealed record BiddingWait(int Hand, TimeSpan For, DateTimeOffset At);

/// <summary>The deal the pairing reveal held back flies in now. <paramref name="Bidding"/>: the bidding waits for it to land.</summary>
public sealed record ReleasedDeal(BiddingWait? Bidding);

/// <summary>
/// The order things happen in on the table. A stage change plays in order: what leaves (the deal, the bids gathered to the
/// winner, the swap's card) keeps the table busy, and what is new with the change (the scene, the action, the trump mark)
/// waits until it is free. A new hand's bidding waits for its deal to land (issue 352), and at the start of a game the deal
/// itself waits for the pairing reveal (issues 337 and 444).
/// <para>
/// It keeps no clock. The page says what time it is, starts the wait an answer asks for and draws what this says. What moves
/// is <see cref="TableMotion"/>'s, and how long each thing takes <see cref="StageTiming"/>'s.
/// </para>
/// </summary>
public sealed class TableStaging
{
  private DateTimeOffset _freeAt;
  private DateTimeOffset _receivedUntil;
  private BiddingWait? _bidding;

  /// <summary>
  /// The deal the reveal held back and released: its hand, whether it flew into the swap hand (Exchanging) or the hand,
  /// until when it is flying in, and whether your hand is done with it. Past bidding too, when a bot's Hoss ended the
  /// bidding while the reveal was up (issue 444). The swap hand and the hand are two components, so the first stage
  /// change that draws the other one ends your hand's part for good (<see cref="FollowTheReleasedDeal"/>): the cards
  /// show still there, and never fly in twice. The seats' backs are drawn by the same components in every stage, so
  /// theirs plays out its time.
  /// </summary>
  private (int Hand, bool Swap, DateTimeOffset Until, bool HandDone)? _released;

  /// <summary>What the table animates now, from the last two views shown.</summary>
  public TableMotion Motion { get; private set; } = TableMotion.None;

  /// <summary>Your move just arrived (not the table opening on it): the banner nudges.</summary>
  public bool MoveArrived { get; private set; }

  // A wait is set once, with its change, so a re-read never retimes an entrance already running.

  /// <summary>How long the stage's scene waited to come in, counted from its change.</summary>
  public TimeSpan SceneWait { get; private set; }

  /// <summary>The same for the main action.</summary>
  public TimeSpan ActionWait { get; private set; }

  /// <summary>The same for the trump mark.</summary>
  public TimeSpan TrumpWait { get; private set; }

  /// <summary>Whether the reveal is due was decided: once, when the table opens.</summary>
  public bool RevealDecided { get; private set; }

  /// <summary>The pairing reveal is up: the deal, and the bidding on the felt, wait for it.</summary>
  public bool RevealShows { get; private set; }

  /// <summary>The table changed from <paramref name="before"/> (null: it has just opened) to <paramref name="view"/>.</summary>
  /// <returns>The wait to start when a new hand was dealt, or null.</returns>
  public BiddingWait? Follow(TableView? before, TableView? view, StageTiming timing, bool reducedMotion, DateTimeOffset now)
  {
    Motion = view is null ? TableMotion.None : TableMotion.Next(Motion, before, view);
    MoveArrived = before is { IsMyMove: false } && view is { IsMyMove: true };
    FollowTheReleasedDeal(view);
    if (view is null || before is null)
    {
      (SceneWait, ActionWait, TrumpWait) = (TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero);
      return null;
    }

    BusyUntil(now + TableMotion.Busy(before, view, Motion, timing));
    var wait = _freeAt > now ? _freeAt - now : TimeSpan.Zero;
    if (view.Stage != before.Stage)
      SceneWait = wait;
    if (TableMotion.ActionOf(view) != TableMotion.ActionOf(before))
      ActionWait = wait;
    if (view.TrumpShown is not null && before.TrumpShown is null)
      TrumpWait = wait;
    if (TableMotion.JustReceived(before, view))
      _receivedUntil = now + timing.Received;
    return Motion.Dealt && view.Game.HandNumber != before.Game.HandNumber ? HoldBidding(view, timing, reducedMotion, now) : null;
  }

  /// <summary>Something on the table is still on its way.</summary>
  public bool Busy(DateTimeOffset now) => now < _freeAt;

  /// <summary>
  /// The partner's card landing in the lone player's hand, only while it plays: a card drawn afresh later (it takes taps
  /// again, or stops taking them) never lands a second time.
  /// </summary>
  public Card? Received(DateTimeOffset now) => now < _receivedUntil ? Motion.Received : null;

  /// <summary>The pairing reveal is up, or this hand's bidding waits for its deal to land.</summary>
  public bool BiddingHeld(TableView? view, DateTimeOffset now) => RevealShows
    || view is { Stage: GameStage.Bidding } && _bidding is { } held && view.Game.HandNumber == held.Hand && now < held.At;

  /// <summary>
  /// The deal has settled: the bidding comes in, the bids made meanwhile landing in the order they were made. False when the
  /// table has moved on, the reveal is up, or a later wait (the deal the reveal released) replaced <paramref name="wait"/>.
  /// </summary>
  public bool OpenBidding(TableView? view, BiddingWait wait)
  {
    if (wait != _bidding || view is not { Stage: GameStage.Bidding } || view.Game.HandNumber != wait.Hand || RevealShows)
      return false;
    _bidding = null;   // over now, even when the timer fired a hair before the clock reads its due time
    Motion = Motion with
    {
      SceneEntered = true,
      ActionEntered = TableMotion.ActionOf(view) != TableAction.None,
      BidsPlaced = view.Game.Bids.Select(b => b.Seat).ToHashSet(),
      HighBidRaised = view.HighBid is not null,
      // The first bidder's ring closes in now, not during the deal.
      TurnArrived = view.Game.CurrentSeat is { } seat && view.IsTurn(seat) ? seat : Motion.TurnArrived,
    };
    (SceneWait, ActionWait) = (TimeSpan.Zero, TimeSpan.Zero);
    MoveArrived = view.IsMyMove;
    return true;
  }

  /// <summary>The table opens: the pairing reveal comes up at the start of a game (<see cref="PairingRevealRule"/>).</summary>
  public void DecideReveal(TableView view, bool justStarted)
  {
    RevealDecided = true;
    RevealShows = PairingRevealRule.Eligible(view, justStarted);
  }

  /// <summary>
  /// The pairing reveal is over (finished, tapped or Escaped away): the deal it held back flies in now, in whichever stage the
  /// table has reached, and the table waits for it to land. Null when nothing was dealt yet, or no reveal is up.
  /// </summary>
  public ReleasedDeal? EndReveal(TableView? view, StageTiming timing, bool reducedMotion, DateTimeOffset now)
  {
    if (!RevealShows)
      return null;
    RevealShows = false;
    if (view is null || (view.Hand.Count == 0 && !view.Game.Players.Any(p => p.Cards > 0)))
      return null;

    var until = now + timing.DealSettled(reducedMotion);
    _released = (view.Game.HandNumber, view.Stage == GameStage.Exchanging, until, HandDone: false);
    BusyUntil(until);
    return new(view.Stage == GameStage.Bidding ? HoldBidding(view, timing, reducedMotion, now) : null);
  }

  /// <summary>Your cards fly in from the dealer: a deal seen on this table, or the deal released after the pairing reveal.</summary>
  public bool HandFliesIn(TableView? view, DateTimeOffset now) =>
    !RevealShows && (Motion.Dealt || (_released is { HandDone: false } && ReleasedDealFlies(view, now)));

  /// <summary>The seats' card backs: the same components in every stage, so the released deal's time alone ends theirs.</summary>
  public bool BacksFlyIn(TableView? view, DateTimeOffset now) => !RevealShows && (Motion.Dealt || ReleasedDealFlies(view, now));

  private bool ReleasedDealFlies(TableView? view, DateTimeOffset now) =>
    _released is { } released && view?.Game.HandNumber == released.Hand && now < released.Until;

  /// <summary>Your hand's part of the released deal ends for good once a stage change draws the other hand component.</summary>
  private void FollowTheReleasedDeal(TableView? view)
  {
    if (_released is { HandDone: false } released && view is not null && (view.Stage == GameStage.Exchanging) != released.Swap)
      _released = released with { HandDone = true };
  }

  /// <summary>
  /// A new hand's bids, bid pad and YOUR BID come in once the dealt cards have landed and the table has rested
  /// (<see cref="StageTiming.DealSettled"/>); a bid that arrived meanwhile lands then. The bots' first bid waits as long on
  /// the server (BotSettings.FirstBidDelay), so normally there is none.
  /// </summary>
  private BiddingWait HoldBidding(TableView view, StageTiming timing, bool reducedMotion, DateTimeOffset now)
  {
    var settled = timing.DealSettled(reducedMotion);
    BusyUntil(now + settled);
    return _bidding = new(view.Game.HandNumber, settled, now + settled);
  }

  private void BusyUntil(DateTimeOffset at)
  {
    if (at > _freeAt)
      _freeAt = at;
  }
}
