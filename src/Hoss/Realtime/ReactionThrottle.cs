using Hoss.Features.QuickReactions;

namespace Hoss.Realtime;

/// <summary>
/// One quick reaction per seat per <see cref="QuickReactions.Gap"/>, kept in memory (one app copy, ADR 0006): a restart
/// forgets it, which at worst lets one reaction through early. Only a reaction let through starts the wait over.
/// </summary>
public sealed class ReactionThrottle(TimeProvider clock)
{
  // Past this many seats remembered, the ones whose wait is over are dropped (they would be let through anyway).
  private const int Prune = 1024;

  private readonly Lock _taking = new();
  private readonly Dictionary<(int GameId, int Seat), DateTimeOffset> _last = [];

  /// <summary>Takes the seat's turn to react now; false when it reacted less than the gap ago.</summary>
  public bool TryTake(int gameId, int seat)
  {
    var now = clock.GetUtcNow();
    lock (_taking)
    {
      if (_last.TryGetValue((gameId, seat), out var last) && now - last < QuickReactions.Gap)
        return false;

      if (_last.Count >= Prune)
        foreach (var done in _last.Where(l => now - l.Value >= QuickReactions.Gap).Select(l => l.Key).ToList())
          _last.Remove(done);
      _last[(gameId, seat)] = now;
      return true;
    }
  }
}
