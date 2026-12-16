namespace Hoss.Features.LessonHold;

/// <summary>
/// The lesson hold (LEARN TO PLAY): while the coach shows something on the felt that the learner reads, their page asks
/// the server to keep the bots from moving, and lets them go on NEXT, GOT IT or SKIP. One SignalR call to the game hub
/// (<see cref="Method"/>); held <b>in memory only</b>, never stored, never in the stream, never logged. The hub checks the
/// seat's token as <c>SeatGuard</c> does and holds only a table where the caller is the one person seated (every other
/// seat a bot), so it can never keep people waiting. A hold lets go by itself after <see cref="Longest"/>.
/// </summary>
public static class LessonHold
{
  /// <summary>The hub method: <c>HoldForLesson(gameId, playerId, seatToken, hold)</c> → <see cref="LessonHoldOutcome"/>.</summary>
  public const string Method = "HoldForLesson";

  /// <summary>The longest a hold keeps the bots waiting; past it they move as if it was released.</summary>
  public static readonly TimeSpan Longest = TimeSpan.FromSeconds(60);
}

/// <summary>What the hub did with a hold or a release.</summary>
public enum LessonHoldOutcome
{
  /// <summary>The bots wait (until the release, or <see cref="LessonHold.Longest"/>).</summary>
  Held,

  /// <summary>The bots move again (also the answer when nothing was held).</summary>
  Released,

  /// <summary>No such game, or no person seated there under that player id (a bot, or someone who left).</summary>
  NotSeated,

  /// <summary>The seat's token is missing or wrong.</summary>
  SeatTokenRequired,

  /// <summary>Another person sits at the table: their game is never held for someone else's lesson.</summary>
  NotAlone,
}
