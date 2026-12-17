namespace Hoss.RateLimits;

/// <summary>The requests that are rate limited (docs/decisions/0011-rate-limits.md).</summary>
public enum LimitedAction
{
  /// <summary>Opening a game: <c>POST /api/games</c>, <c>/api/games/with-bots</c> and a rematch.</summary>
  OpenGame,

  /// <summary>Taking a seat: <c>POST /api/games/{id}/players</c>.</summary>
  Join,

  /// <summary>Sending feedback: <c>POST /api/feedback</c>.</summary>
  Feedback,

  /// <summary>Opening a page's live connection (a Blazor circuit): <c>POST /_blazor/negotiate</c>.</summary>
  Connect,
}

/// <summary>
/// One limit: at most <see cref="Count"/> requests in each fixed <see cref="Window"/> (aligned to UTC: a minute starts
/// on the minute, a day at midnight), counted per client or for everyone together.
/// </summary>
public sealed record Limit(string Name, int Count, TimeSpan Window, bool PerClient);

/// <summary>Which request is which <see cref="LimitedAction"/>, and each action's limits.</summary>
public static class RateLimitRules
{
  /// <summary>The action <paramref name="method"/> <paramref name="path"/> is, or null when it isn't limited.</summary>
  public static LimitedAction? ActionFor(string method, string? path) => throw new NotImplementedException();

  /// <summary>Every limit of <paramref name="action"/>; a request must fit all of them.</summary>
  public static IReadOnlyList<Limit> LimitsFor(LimitedAction action) => throw new NotImplementedException();
}
