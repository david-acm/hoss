using Hoss.Domain;

namespace Hoss.Features.LeaveGame;

/// <summary>Stub: leaves the game for a player who was away too long (docs/away.md).</summary>
public sealed class AwayLeaver
{
  public Task<AwayEnd> LeaveAsync(int gameId, PlayerId player, CancellationToken ct) => Task.FromResult(AwayEnd.Over);
}
