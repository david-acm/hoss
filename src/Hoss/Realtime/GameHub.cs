using Microsoft.AspNetCore.SignalR;

namespace Hoss.Realtime;

/// <summary>Mapped at <c>/hubs/game</c>. Clients only listen; every change is pushed by <see cref="GameChangedHandler"/>.</summary>
public sealed class GameHub : Hub
{
  public static string GroupFor(int gameId) => $"game-{gameId}";

  public Task JoinGame(int gameId) => throw new NotImplementedException();
}
