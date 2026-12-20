using Hoss.Domain;

namespace Hoss.Features.LeaveGame;

/// <summary>A person leaves the game in play. The player comes from the route; there is no body.</summary>
public record LeaveGame(PlayerId PlayerId);
