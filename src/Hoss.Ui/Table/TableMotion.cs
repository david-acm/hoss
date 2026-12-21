using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Theme;

namespace Hoss.Ui.Table;

/// <summary>The main action the viewer has at the bottom of the table; a change of it slides the action area in.</summary>
public enum TableAction
{
  None,
  Deal,
  Bid,
  Trump,
  Swap,
  Give,
  Play,
}

/// <summary>
/// What the table animates, read from two views: the one on screen and the one just fetched (the server
/// only says "something changed"). The page renders these as classes and attributes; CSS does the moving.
/// <para>
/// Each kind of motion stays until a change of its own kind replaces it, so a push that re-reads the same
/// table (or a bot's bid 800 ms into the deal) never cuts a running animation short. The deal stops once
/// bidding is over; the Hoss swap's discard and hand-over stop with their hand.
/// </para>
/// </summary>
public sealed record TableMotion
{
  public static TableMotion None { get; } = new();

  /// <summary>The hand the motion belongs to.</summary>
  public int Hand { get; init; }

  /// <summary>A new hand was just dealt: cards fly from the dealer to every seat.</summary>
  public bool Dealt { get; init; }

  /// <summary>Trump was just named (a view showing it after one without): the watermark is revealed once.</summary>
  public bool TrumpRevealed { get; init; }

  /// <summary>The stage changed: the felt's content slides in.</summary>
  public bool SceneEntered { get; init; }

  /// <summary>The main action changed: the action area slides in.</summary>
  public bool ActionEntered { get; init; }

  /// <summary>Seats whose bid just appeared.</summary>
  public IReadOnlySet<int> BidsPlaced { get; init; } = new HashSet<int>();

  /// <summary>The high bid on the felt just changed.</summary>
  public bool HighBidRaised { get; init; }

  /// <summary>The seat the turn just moved to.</summary>
  public int? TurnArrived { get; init; }

  /// <summary>Our score before it just changed (it counts up from here), or null if it did not.</summary>
  public int? ScoreUsFrom { get; init; }

  /// <summary>Their score before it just changed, or null if it did not.</summary>
  public int? ScoreThemFrom { get; init; }

  /// <summary>The score change came from a Hoss or Double Hoss hand: the big pop.</summary>
  public bool BigSwing { get; init; }

  /// <summary>The card the lone player just gave up (it slides away face down).</summary>
  public Card? Discarded { get; init; }

  /// <summary>The partner's card that just landed in the lone player's hand.</summary>
  public Card? Received { get; init; }

  /// <summary>For everyone else: a face-down card crossing from the partner to the lone player.</summary>
  public (SeatPosition From, SeatPosition To)? HandedOver { get; init; }

  public bool Equals(TableMotion? other) =>
    other is not null && Hand == other.Hand && Dealt == other.Dealt && TrumpRevealed == other.TrumpRevealed && SceneEntered == other.SceneEntered
    && ActionEntered == other.ActionEntered && BidsPlaced.SetEquals(other.BidsPlaced) && HighBidRaised == other.HighBidRaised
    && TurnArrived == other.TurnArrived && ScoreUsFrom == other.ScoreUsFrom && ScoreThemFrom == other.ScoreThemFrom
    && BigSwing == other.BigSwing && Discarded == other.Discarded && Received == other.Received && HandedOver == other.HandedOver;

  public override int GetHashCode() => HashCode.Combine(Hand, Dealt, TurnArrived, ScoreUsFrom, ScoreThemFrom, Discarded, Received);

  /// <summary>The motion after <paramref name="after"/> replaces <paramref name="before"/> on screen.</summary>
  public static TableMotion Next(TableMotion current, TableView? before, TableView after)
  {
    if (before is null)
      return None;

    var newHand = after.Game.HandNumber != before.Game.HandNumber;
    var sameHand = !newHand && current.Hand == after.Game.HandNumber;
    // A new hand starts from a still table: nothing of the last hand's motion carries over.
    var motion = (newHand ? None : current) with { Hand = after.Game.HandNumber };

    // The deal: a new hand in bidding. It keeps going through the first bids and ends with bidding.
    var dealt = newHand && after.Stage == GameStage.Bidding;
    motion = motion with { Dealt = dealt || (sameHand && current.Dealt && after.Stage == GameStage.Bidding) };

    // Trump appears on the felt once, when it is named; it stays revealed (and still) until it goes with the hand.
    if (after.TrumpShown is null)
      motion = motion with { TrumpRevealed = false };
    else if (before.TrumpShown is null)
      motion = motion with { TrumpRevealed = true };

    if (after.Stage != before.Stage)
      motion = motion with { SceneEntered = true };
    if (ActionOf(after) != ActionOf(before))
      motion = motion with { ActionEntered = true };

    var earlier = newHand ? 0 : before.Game.Bids.Count;
    if (after.Game.Bids.Count > earlier)
      motion = motion with { BidsPlaced = after.Game.Bids.Skip(earlier).Select(b => b.Seat).ToHashSet() };
    if (after.HighBid is { } high && high != (newHand ? null : before.HighBid))
      motion = motion with { HighBidRaised = true };
    else if (after.Game.Bids.Count > earlier)
      motion = motion with { HighBidRaised = false };

    if (after.Game.CurrentSeat is { } seat && after.IsTurn(seat) && (seat != before.Game.CurrentSeat || !before.IsTurn(seat)))
      motion = motion with { TurnArrived = seat };

    if (after.ScoreUs != before.ScoreUs || after.ScoreThem != before.ScoreThem)
      motion = motion with
      {
        ScoreUsFrom = after.ScoreUs != before.ScoreUs ? before.ScoreUs : null,
        ScoreThemFrom = after.ScoreThem != before.ScoreThem ? before.ScoreThem : null,
        BigSwing = after.Game.LastHand?.WinningBid.Bid is Bid.Hoss or Bid.DoubleHoss,
      };

    motion = motion with
    {
      Discarded = Discard(before, after) ?? (sameHand && after.Stage == GameStage.Exchanging ? current.Discarded : null),
      Received = Receive(before, after) ?? (sameHand && after.Game.ReceivedCard == current.Received ? current.Received : null),
      HandedOver = HandOver(before, after) ?? (sameHand && after.Stage == GameStage.Playing ? current.HandedOver : null),
    };

    return motion;
  }

  /// <summary>
  /// How long what this change sets going on the table keeps it busy: the deal of a new hand, the bids gathered to
  /// the winner as bidding ends, the partner's card crossing to the lone player (or landing in their hand). The next
  /// stage's scene, its action and the trump mark wait for it, so a stage change plays in order, never on top of it.
  /// Zero when nothing leaves.
  /// </summary>
  public static TimeSpan Busy(TableView before, TableView after, TableMotion motion, StageTiming timing)
  {
    var busy = TimeSpan.Zero;
    if (motion.Dealt && after.Game.HandNumber != before.Game.HandNumber)
      busy = Max(busy, timing.Dealt);
    if (before.Stage == GameStage.Bidding && after.Game.HandNumber == before.Game.HandNumber && after.BidsGatherTo is not null
        && after.Stage is GameStage.SelectingTrump or GameStage.Exchanging or GameStage.Playing)
      busy = Max(busy, timing.Cards.BidsGathered(landing: motion.BidsPlaced.Count > 0));
    if (Receive(before, after) is not null)
      busy = Max(busy, timing.Received);
    if (HandOver(before, after) is not null)
      busy = Max(busy, timing.Crossing);
    return busy;
  }

  /// <summary>The partner's card just landed in the viewer's hand (the lone player's view of the swap ending).</summary>
  public static bool JustReceived(TableView before, TableView after) => Receive(before, after) is not null;

  private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;

  /// <summary>
  /// The card's place in the deal (0 for the first card dealt): one card a seat a round, starting left of
  /// the dealer, six rounds. The delay before it flies is this times the deal step.
  /// </summary>
  public static int DealStep(TableView view, int seat, int card) =>
    card * Seat.Count + (seat - (view.Game.Dealer ?? 0) - 1 + 2 * Seat.Count) % Seat.Count;

  /// <summary>
  /// Where a seat's dealt cards come from, relative to the seat, in table units (x right, y down): the
  /// dealer's place minus the seat's. The dealer's own cards rise from just in front of them.
  /// </summary>
  public static (double X, double Y) DealFrom(TableView view, int seat)
  {
    var dealer = Place(view.PositionOf(view.Game.Dealer ?? seat));
    var to = Place(view.PositionOf(seat));
    return (dealer.X - to.X, dealer.Y - to.Y) is (0, 0) ? (0, 0.5) : (dealer.X - to.X, dealer.Y - to.Y);
  }

  /// <summary>The main action at the bottom of the table for this viewer.</summary>
  public static TableAction ActionOf(TableView view) =>
    view.Stage == GameStage.Playing ? TableAction.Play
    : view.IsMyBid ? TableAction.Bid
    : view.NamesTrump ? TableAction.Trump
    : view.IsAskingPartner ? TableAction.Swap
    : view.IsGivingCard ? TableAction.Give
    : view.Stage == GameStage.ReadyToDeal && view.IsDealer ? TableAction.Deal
    : TableAction.None;

  private static (int X, int Y) Place(SeatPosition position) => position switch
  {
    SeatPosition.Bottom => (0, 1),
    SeatPosition.Left => (-1, 0),
    SeatPosition.Top => (0, -1),
    _ => (1, 0),
  };

  /// <summary>The lone player's view right after the swap went in: the card that left their hand.</summary>
  private static Card? Discard(TableView before, TableView after) =>
    before.IsAskingPartner && after.Stage == GameStage.Exchanging && after.Game.PartnerAsk is not null
      ? before.Hand.Except(after.Hand).Cast<Card?>().FirstOrDefault()
      : null;

  /// <summary>The lone player's view right after the partner gave: the card now in their hand.</summary>
  private static Card? Receive(TableView before, TableView after) =>
    after.Game.ReceivedCard is { } card && after.Seated && after.Game.LoneSeat == after.MySeat
    && before.Game.ReceivedCard != card && after.Hand.Contains(card)
      ? card
      : null;

  /// <summary>Everyone else's view of the partner's card going across (none when the lone player skipped).</summary>
  private static (SeatPosition, SeatPosition)? HandOver(TableView before, TableView after) =>
    before.Stage == GameStage.Exchanging && after.Stage == GameStage.Playing
    && before.Game.PartnerAsk is { Request: not PartnerCardRequest.Skip }
    && after.Game.SittingOut is { } partner && after.Game.LoneSeat is { } lone
    && !(after.Seated && after.MySeat == lone)
      ? (after.PositionOf(partner), after.PositionOf(lone))
      : null;
}

/// <summary>
/// The theme's timings of a stage change, on the same tokens the CSS animates with (<see cref="CardMotion"/>,
/// <see cref="HossMotion"/>): how long the deal, the bids' gather and the swap's card keep the table busy.
/// </summary>
public sealed record StageTiming(CardMotion Cards, TimeSpan Quick, TimeSpan Move, TimeSpan Pop, TimeSpan DealStep, TimeSpan Deal)
{
  /// <summary>The swap's card crosses the table in <see cref="Move"/> times this (PlayingCard.razor.css: card-handover, card-receive).</summary>
  public const double CrossingScale = 1.4;

  public static StageTiming For(HossTheme theme) => new(CardMotion.For(theme.Palette), CardMotion.Ms(theme.Motion.Quick),
    CardMotion.Ms(theme.Motion.Move), CardMotion.Ms(theme.Motion.Pop), CardMotion.Ms(theme.Motion.DealStep), CardMotion.Ms(theme.Motion.Deal));

  /// <summary>The whole deal: 24 cards a deal step apart, the last one landing a flight later.</summary>
  public TimeSpan Dealt => DealStep * (Seat.Count * TableView.TricksPerHand - 1) + Deal;

  /// <summary>How long the table rests after the last dealt card lands before the bidding comes in (issue 352).</summary>
  public static TimeSpan BiddingCoolOff { get; } = TimeSpan.FromSeconds(1);

  /// <summary>
  /// When a new hand's bidding may come in, from the deal: the last card landed (<see cref="Dealt"/>; under reduced
  /// motion the cards only fade in, <see cref="Quick"/>) and the table has rested (<see cref="BiddingCoolOff"/>).
  /// The bots' first bid waits as long on the server (BotSettings.FirstBidDelay, sized from the slower theme).
  /// </summary>
  public TimeSpan DealSettled(bool reducedMotion) => (reducedMotion ? Quick : Dealt) + BiddingCoolOff;

  /// <summary>The partner's card crossing the table, as everyone else sees it.</summary>
  public TimeSpan Crossing => Move * CrossingScale;

  /// <summary>The partner's card landing in the lone player's hand, then its FROM tag popping.</summary>
  public TimeSpan Received => Quick + Crossing + Pop;
}
