using Hoss.Domain;
using Hoss.Features.QuickReactions;
using Microsoft.AspNetCore.SignalR;
using Polecat;

namespace Hoss.Realtime;

/// <summary>
/// Mapped at <c>/hubs/game</c>. After <c>JoinGame(gameId)</c> a client receives a <c>GameChanged</c> push with the
/// public view whenever a command on that game commits, and fetches its own cards with
/// <c>GET /api/games/{id}?playerId=N</c> (see <see cref="GameChangedHandler"/>). The one thing a client says here is a
/// quick reaction (<see cref="React"/>): ephemeral, relayed to the group, never stored.
/// </summary>
public sealed class GameHub(IDocumentStore store, ReactionThrottle throttle) : Hub
{
  public static string GroupFor(int gameId) => $"game-{gameId}";

  public Task JoinGame(int gameId) => Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(gameId));

  /// <summary>
  /// A seated person's quick reaction (<see cref="QuickReactions"/>): only a known reaction id, only with the seat's
  /// token (the same rule as <c>SeatGuard</c>), at most one per seat per <see cref="QuickReactions.Gap"/>. Sent to the
  /// game's group as one <see cref="ReactionSent"/>, with a bot's occasional answer; nothing is stored or logged.
  /// </summary>
  public Task<ReactOutcome> React(int gameId, int playerId, string? seatToken, string reaction) => throw new NotImplementedException($"{store}{throttle}");
}
