using Polecat;

namespace Hoss.DataRequests;

/// <summary>What a removal did (stub).</summary>
public enum RedactionResult { Removed, DryRun, GameNotFound, PlayerNotFound, StillInPlay, CheckFailed }

/// <summary>Removes a person's name from a game and its rematches (stub).</summary>
public sealed class PlayerRedaction(IDocumentStore store, TimeProvider clock)
{
  public Task<RedactionResult> RedactAsync(int gameId, string name, bool dryRun, bool force, TextWriter output, CancellationToken ct = default) =>
    throw new NotImplementedException($"{store}{clock}");
}
