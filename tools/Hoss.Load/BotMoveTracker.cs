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


  /// <summary>The gap of the bot move <paramref name="view"/> shows, if it shows exactly one after a view that had it due.</summary>
  public TimeSpan? Observe(GameResponse view, TimeSpan at)
  => throw new NotImplementedException();

  /// <summary>A bot is to move a bid (not the hand's first) or a card.</summary>
  public static bool BotDue(GameResponse view) => throw new NotImplementedException();

  /// <summary>How many moves of this stage a view shows: bids made, or cards played this hand.</summary>
  public static int Progress(GameResponse view) => throw new NotImplementedException();

  private static bool OneMoveApart(GameResponse before, GameResponse after)
  {
    if (before.HandNumber != after.HandNumber)
      return false;
    if (before.Stage == GameStage.Bidding)
      return after.Stage == GameStage.Bidding ? Progress(after) == Progress(before) + 1 : after.Stage == GameStage.SelectingTrump && after.Bids.Count == before.Bids.Count + 1;
    return after.Stage == GameStage.Playing && Progress(after) == Progress(before) + 1;
  }
}
