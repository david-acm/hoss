namespace Hoss.Features.SummaryReady;

/// <summary>
/// Ephemeral hand-summary readiness (issue #349): when a seated human taps CONTINUE to close the hand summary,
/// their page sends one SignalR call (<see cref="DismissMethod"/>). Once every seated human who can dismiss for
/// that hand has done so, the server wakes any waiting bot dealer immediately and pushes <see cref="ReadyMethod"/>
/// so a human dealer's NEXT HAND button unlocks early. Kept in memory only, never stored, never in the event stream.
/// </summary>
public static class SummaryReady
{
  /// <summary>The hub method: <c>DismissHandSummary(gameId, playerId, seatToken, handNumber)</c> → <see cref="SummaryDismissOutcome"/>.</summary>
  public const string DismissMethod = "DismissHandSummary";

  /// <summary>What the hub sends the game's group once all waiting humans have dismissed: one <see cref="SummaryReadyNotice"/>.</summary>
  public const string ReadyMethod = "HandSummaryReady";
}

/// <summary>Every seated human waiting on <paramref name="HandNumber"/> in <paramref name="GameId"/> has dismissed the summary.</summary>
public sealed record SummaryReadyNotice(int GameId, int HandNumber);

/// <summary>What the hub did with a hand-summary dismiss.</summary>
public enum SummaryDismissOutcome
{
  /// <summary>Recorded; still waiting on another seated human.</summary>
  Recorded,

  /// <summary>Every seated human waiting on this hand has dismissed (bot dealer wakes / human dealer unlocks).</summary>
  AllReady,

  /// <summary>No such game, or no person seated there under that player id (a bot, or someone who left).</summary>
  NotSeated,

  /// <summary>The seat's token is missing or wrong.</summary>
  SeatTokenRequired,

  /// <summary>The game is not waiting to deal after that hand (already dealt, wrong hand number, or finished).</summary>
  StaleHand,
}
