namespace Hoss.Features.LeaveGame;

/// <summary>
/// A seated player's page tells the game hub whether it is on screen (<see cref="Method"/>): as it opens, each time it is
/// hidden or shown again, and after every reconnect. The server counts the time a seat has no page on screen
/// (docs/away.md); nothing of it is stored or logged but the leaving it can end in.
/// </summary>
public static class PageShown
{
  /// <summary>The hub method: <c>PageShown(gameId, playerId, seatToken, shown)</c> → <see cref="PageShownOutcome"/>.</summary>
  public const string Method = "PageShown";
}

/// <summary>What the hub did with it.</summary>
public enum PageShownOutcome
{
  /// <summary>The server knows this seat's page is on screen, or is not.</summary>
  Noted,

  /// <summary>No such game, or no person's seat under that player id.</summary>
  NotSeated,

  /// <summary>The seat's token is missing or wrong.</summary>
  SeatTokenRequired,
}
