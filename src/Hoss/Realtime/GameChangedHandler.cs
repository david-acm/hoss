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

    await hub.Clients.Group(GameHub.GroupFor(message.GameId)).SendAsync(Method, GameView.For(game, viewer: null), ct);
  }
}
