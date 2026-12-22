using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Load;

/// <summary>
/// Bot lateness, measured from the person's side of a bot table (docs/load-testing.md#reading-summaryjson): the time from
/// the push that showed a bot was due to move to the push that showed its move, against the bot's own wait (1.1-1.5 s,
/// <c>Bots:MoveDelayMin/Max</c>). Only a single bot move between two views counts (a bid after the first of a hand, or a
/// card), so the first bid's extra wait, the deal's and the views that skipped a move never skew it. Feed it each view the
/// person read after a push, with the time that push arrived; one tracker per table, views in order.
/// </summary>
public sealed class BotMoveTracker
{
  /// <summary>The longest a bot waits before a move on purpose (<c>Bots:MoveDelayMax</c>): anything past it is late.</summary>
  public static readonly TimeSpan ExpectedMax = TimeSpan.FromMilliseconds(1500);

  private (GameResponse View, TimeSpan At)? _due;
  private long _lastVersion = -1;

  /// <summary>The gap of the bot move <paramref name="view"/> shows, if it shows exactly one after a view that had it due.</summary>
  public TimeSpan? Observe(GameResponse view, TimeSpan at)
  {
    if (view.Version <= _lastVersion)
      return null;   // a view already seen (two pushes read at once): its first arrival counts
    _lastVersion = view.Version;

    TimeSpan? gap = null;
    if (_due is var (before, dueAt) && OneMoveApart(before, view))
      gap = at - dueAt;

    _due = BotDue(view) ? (view, at) : null;
    return gap;
  }

  /// <summary>A bot is to move a bid (not the hand's first) or a card.</summary>
  public static bool BotDue(GameResponse view) =>
    view.Stage is GameStage.Bidding or GameStage.Playing
    && !(view.Stage == GameStage.Bidding && view.Bids.Count == 0)
    && view.Players.Any(p => p.Seat == view.CurrentSeat && p.Bot is not null);

  /// <summary>How many moves of this stage a view shows: bids made, or cards played this hand.</summary>
  public static int Progress(GameResponse view) => view.Stage == GameStage.Bidding
    ? view.Bids.Count
    : (view.TricksTaken.NorthSouth + view.TricksTaken.EastWest) * (view.LoneSeat is null ? 4 : 3) + (view.CurrentTrick?.Plays.Count ?? 0);

  private static bool OneMoveApart(GameResponse before, GameResponse after)
  {
    if (before.HandNumber != after.HandNumber)
      return false;
    if (before.Stage == GameStage.Bidding)
      return after.Stage == GameStage.Bidding ? Progress(after) == Progress(before) + 1 : after.Stage == GameStage.SelectingTrump && after.Bids.Count == before.Bids.Count + 1;
    return after.Stage == GameStage.Playing && Progress(after) == Progress(before) + 1;
  }
}
