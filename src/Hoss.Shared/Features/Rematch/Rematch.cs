using Hoss.Domain;

namespace Hoss.Features.Rematch;

/// <summary>
/// A seated player asks for the next game with the same table. The player comes from the route; the
/// endpoint picks <paramref name="NewGameId"/> (used only if no rematch was started yet). There is no body.
/// </summary>
public record Rematch(PlayerId PlayerId, GameId NewGameId);
