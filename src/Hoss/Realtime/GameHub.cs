using Microsoft.AspNetCore.SignalR;

namespace Hoss.Realtime;

/// <summary>
/// Mapped at <c>/hubs/game</c>. Clients only listen: after <c>JoinGame(gameId)</c> they receive a
/// <c>GameChanged</c> push with the public view whenever a command on that game commits, and fetch their
/// own cards with <c>GET /api/games/{id}?playerId=N</c> (see <see cref="GameChangedHandler"/>).
/// </summary>
public sealed class GameHub : Hub
{
  public static string GroupFor(int gameId) => $"game-{gameId}";

  public Task JoinGame(int gameId) => Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(gameId));
}
