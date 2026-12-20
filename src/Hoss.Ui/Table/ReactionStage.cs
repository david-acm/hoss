namespace Hoss.Ui.Table;

/// <summary>A reaction on screen since <paramref name="Since"/>; <paramref name="Id"/> keys its element.</summary>
public sealed record ShownReaction(long Id, Reaction Reaction, DateTimeOffset Since)
{
  /// <summary>Past its hold: fading out.</summary>
  public bool Leaving(DateTimeOffset now) => now - Since >= ReactionStage.Hold;
}

/// <summary>
/// What is on screen over time: one bubble per seat (a newer one replaces it), one centre burst, and while a burst
/// holds the seats stay quiet. Each holds <see cref="Hold"/>, then fades for <see cref="Fade"/> and is gone. Times are
/// passed in, so this is pure.
/// </summary>
public sealed class ReactionStage
{
  public static readonly TimeSpan Hold = TimeSpan.FromMilliseconds(1800);   // the owner: long enough to read (was 1200)
  public static readonly TimeSpan Fade = TimeSpan.FromMilliseconds(350);

  private readonly List<ShownReaction> _shown = [];
  private readonly Dictionary<int, string> _lastSaid = [];
  private long _next;

  /// <summary>The last word each seat said (<see cref="Reactions.CentreKey"/> for the centre).</summary>
  public IReadOnlyDictionary<int, string> LastSaid => _lastSaid;

  /// <summary>Puts <paramref name="reactions"/> on stage at <paramref name="now"/>; returns what shows.</summary>
  public IReadOnlyList<ShownReaction> Add(IEnumerable<Reaction> reactions, DateTimeOffset now)
  {
    Prune(now);
    foreach (var reaction in reactions.OrderByDescending(r => r.Centre))
    {
      if (reaction.Centre)
        _shown.Clear();
      else if (_shown.Any(s => s.Reaction.Centre && !s.Leaving(now)))
        continue;
      else
        _shown.RemoveAll(s => s.Reaction.Seat == reaction.Seat);

      _shown.Add(new ShownReaction(++_next, reaction, now));
      _lastSaid[reaction.Seat ?? Reactions.CentreKey] = reaction.Text;
    }

    return [.. _shown];
  }

  /// <summary>What shows at <paramref name="now"/> (gone ones dropped).</summary>
  public IReadOnlyList<ShownReaction> At(DateTimeOffset now)
  {
    Prune(now);
    return [.. _shown];
  }

  /// <summary>When the stage next changes by itself (a bubble starts fading or goes), or null when it is empty.</summary>
  public DateTimeOffset? NextChange(DateTimeOffset now)
  {
    Prune(now);
    return _shown.Count == 0 ? null
      : _shown.Select(s => s.Leaving(now) ? s.Since + Hold + Fade : s.Since + Hold).Min();
  }

  private void Prune(DateTimeOffset now) => _shown.RemoveAll(s => now - s.Since >= Hold + Fade);
}
