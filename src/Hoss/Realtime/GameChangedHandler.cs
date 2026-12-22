using System.Diagnostics;
using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.GetGame;
using Microsoft.AspNetCore.SignalR;
using Polecat;

namespace Hoss.Realtime;

/// <summary>
/// Turns a committed <see cref="GameChanged"/> into one SignalR push to the game's group. It reloads the
/// snapshot (so it pushes what committed, not what a request thought) and pushes the view with
/// <b>no viewer</b>: every seat's card count, nobody's cards. A push to a group therefore can never leak a
/// hand; each player reads their own cards with <c>GET /api/games/{id}?playerId=N</c>.
/// </summary>
public static class GameChangedHandler
{
  public const string Method = "GameChanged";

  public static async Task Handle(GameChanged message, IQuerySession session, IHubContext<GameHub> hub, CancellationToken ct)
  {
    var game = await session.LoadAsync<HossGame>(GameId.StreamKeyFor(message.GameId), ct);
    if (game is null)
      return;

    // The move's trace (the Wolverine span this runs in, a child of the request that committed): each screen's re-read
    // runs under it, so it joins the same trace (docs/telemetry.md). Null when nothing records traces.
    var trace = Activity.Current;
    trace?.SetTag(Telemetry.Tags.GameId, message.GameId);
    // What-if #405: the series (Lobby and Finished only), as GET /api/games/{id} adds it, so a page can apply the push.
    var series = RematchChain.Shown(game) ? GameView.SeriesOf(await RematchChain.EarlierAsync(session, game, ct), game) : null;
    await hub.Clients.Group(GameHub.GroupFor(message.GameId)).SendAsync(Method,
      GameView.For(game, viewer: null, series) with { TraceParent = TraceParentOf(trace) }, ct);
  }

  /// <summary>The W3C <c>traceparent</c> of <paramref name="activity"/>, or null without one (or with another id format).</summary>
  public static string? TraceParentOf(Activity? activity) =>
    activity is { IdFormat: ActivityIdFormat.W3C } ? activity.Id : null;
}
