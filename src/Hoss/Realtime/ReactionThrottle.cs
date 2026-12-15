namespace Hoss.Realtime;

/// <summary>
/// One quick reaction per seat per <see cref="Hoss.Features.QuickReactions.QuickReactions.Gap"/>, kept in memory (one
/// app copy, ADR 0006): a restart forgets it, which at worst lets one reaction through early.
/// </summary>
public sealed class ReactionThrottle(TimeProvider clock)
{
  /// <summary>Takes the seat's turn to react now; false when it reacted less than the gap ago.</summary>
  public bool TryTake(int gameId, int seat) => throw new NotImplementedException(clock.ToString());
}
