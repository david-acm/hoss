using Hoss.Features.PlayWithBots;
using Microsoft.AspNetCore.Http;

namespace Hoss.RateLimits;

/// <summary>The requests that are rate limited (docs/decisions/0012-rate-limits.md).</summary>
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

  /// <summary>Reading a game: <c>GET /api/games/{id}</c>.</summary>
  Read,

  /// <summary>Holding live connections at once (<see cref="RateLimitRules.LiveConnections"/>), not a rate.</summary>
  Live,
}

/// <summary>A request of a live connection (a Blazor circuit or the game hub).</summary>
public enum LiveRequest
{
  /// <summary>The <c>negotiate</c> that opens one: where a client past the limit is refused.</summary>
  Negotiate,

  /// <summary>The connection itself (its WebSocket, event stream or polls): counted while it is open.</summary>
  Transport,
}

/// <summary>
/// One limit: at most <see cref="Count"/> requests in each fixed <see cref="Window"/> (aligned to UTC: a minute starts
/// on the minute, a day at midnight), counted per client or for everyone together.
/// </summary>
public sealed record Limit(string Name, int Count, TimeSpan Window, bool PerClient);

/// <summary>
/// Which request is which <see cref="LimitedAction"/>, and each action's limits: the owner's starting numbers, to be
/// tuned from the log lines the limits write while the <c>RateLimits</c> flag is off. Only requests that write rows (or,
/// for <see cref="LimitedAction.Connect"/>, hold a circuit's memory) are limited; reads and seat moves are not (a seat
/// move needs the seat's token and the game's rules bound it).
/// </summary>
public static class RateLimitRules
{
  private static readonly IReadOnlyDictionary<LimitedAction, IReadOnlyList<Limit>> Limits = new Dictionary<LimitedAction, IReadOnlyList<Limit>>
  {
    [LimitedAction.OpenGame] =
    [
      PerClient(LimitedAction.OpenGame, 10, TimeSpan.FromMinutes(1), "per minute"),
      PerClient(LimitedAction.OpenGame, 60, TimeSpan.FromHours(1), "per hour"),
      // No overall cap: a few addresses could use it up and stop new games for everyone. The table limits
      // (docs/table-limits.md) bound the tables in play instead.
    ],
    [LimitedAction.Join] = [PerClient(LimitedAction.Join, 30, TimeSpan.FromMinutes(1), "per minute")],
    [LimitedAction.Feedback] =
    [
      PerClient(LimitedAction.Feedback, 5, TimeSpan.FromMinutes(10), "per 10 minutes"),
      PerClient(LimitedAction.Feedback, 20, TimeSpan.FromDays(1), "per day"),
      Overall(LimitedAction.Feedback, 200, TimeSpan.FromDays(1), "per day"),
    ],
    [LimitedAction.Connect] = [PerClient(LimitedAction.Connect, 60, TimeSpan.FromMinutes(1), "per minute")],
  };

  /// <summary>The action <paramref name="method"/> <paramref name="path"/> is, or null when it isn't limited.</summary>
  public static LimitedAction? ActionFor(string method, string? path)
  {
    if (!HttpMethods.IsPost(method) || path is null)
      return null;

    return path.Trim('/').ToLowerInvariant().Split('/') switch
    {
      ["api", "games"] => LimitedAction.OpenGame,
      ["api", "games", var last] when last == WithBots => LimitedAction.OpenGame,
      ["api", "games", var game, "players"] when IsNumber(game) => LimitedAction.Join,
      ["api", "games", var game, "players", var seat, "rematch"] when IsNumber(game) && IsNumber(seat) => LimitedAction.OpenGame,
      ["api", "feedback"] => LimitedAction.Feedback,
      ["_blazor", "negotiate"] => LimitedAction.Connect,
      _ => null,
    };
  }

  public static Limit LiveConnections => throw new NotImplementedException();

  public static LiveRequest? LiveRequestFor(string method, string? path, bool hasConnectionId) => throw new NotImplementedException();

  public static string? ClientOf(LimitedAction action, bool relayed, string? visit, string address) => throw new NotImplementedException();

  /// <summary>Every limit of <paramref name="action"/>; a request must fit all of them.</summary>
  public static IReadOnlyList<Limit> LimitsFor(LimitedAction action) => Limits[action];

  /// <summary>The last segment of <c>POST /api/games/with-bots</c>.</summary>
  private static readonly string WithBots = PlayWithBots.Route.Split('/')[^1];

  private static Limit PerClient(LimitedAction action, int count, TimeSpan window, string per) =>
    new($"{action} per client {per}", count, window, PerClient: true);

  private static Limit Overall(LimitedAction action, int count, TimeSpan window, string per) =>
    new($"{action} overall {per}", count, window, PerClient: false);

  private static bool IsNumber(string segment) => segment.Length > 0 && segment.All(char.IsAsciiDigit);
}
