namespace Hoss.RateLimits;

/// <summary>What <see cref="RequestBudget.Take"/> decided.</summary>
/// <param name="RefusedBy">The limit the request went over, or null when it fits.</param>
/// <param name="RetryAfter">Until <see cref="RefusedBy"/>'s window ends (zero when allowed).</param>
/// <param name="FirstRefusal">The first refusal by that limit, for that client, in that window: the one worth a log line.</param>
public sealed record Verdict(Limit? RefusedBy, TimeSpan RetryAfter, bool FirstRefusal)
{
  public static Verdict Allowed { get; } = new(null, TimeSpan.Zero, false);

  public bool IsAllowed => RefusedBy is null;
}

/// <summary>
/// Counts limited requests (<see cref="RateLimitRules"/>) in memory, one app copy (ADR 0006; a restart forgets it). A
/// request counts against every limit of its action only when it fits all of them, so a refused request uses nothing.
/// The per-client counts are bounded at <see cref="MaxClients"/>; past that a new client is only counted overall.
/// </summary>
public sealed class RequestBudget(TimeProvider clock)
{
  /// <summary>The most clients counted at once, per limit; old windows are dropped first.</summary>
  public const int MaxClients = 50_000;

  /// <summary>The key of an overall limit's one count.</summary>
  private const string Everyone = "";

  private readonly Lock _taking = new();
  private readonly Dictionary<Limit, Dictionary<string, Count>> _counts = [];

  /// <summary>
  /// Takes one <paramref name="action"/> for <paramref name="client"/> now, or for the web pages' own calls when it is
  /// null (<see cref="Hoss.Features.RateLimits.RelayKey"/>: the overall limits only).
  /// </summary>
  public Verdict Take(LimitedAction action, string? client)
  {
    var now = clock.GetUtcNow().ToUnixTimeSeconds();
    var limits = RateLimitRules.LimitsFor(action);
    lock (_taking)
    {
      // Look first, take after: a request refused by one limit must not use up the others.
      var fits = new List<(Dictionary<string, Count> Counts, string Key, long Window)>(limits.Count);
      foreach (var limit in limits)
      {
        if (limit.PerClient && client is null)
          continue;

        var counts = CountsOf(limit);
        var key = limit.PerClient ? client! : Everyone;
        var seconds = (long)limit.Window.TotalSeconds;
        var window = now / seconds;
        var count = counts.GetValueOrDefault(key);
        if (count is not null && count.Window == window && count.Taken >= limit.Count)
        {
          counts[key] = count with { Refused = count.Refused + 1 };
          return new Verdict(limit, TimeSpan.FromSeconds((window + 1) * seconds - now), FirstRefusal: count.Refused == 0);
        }

        if (count is null && !Room(counts, window))
          continue;   // too many clients this window: this one is counted overall only
        fits.Add((counts, key, window));
      }

      foreach (var (counts, key, window) in fits)
      {
        var count = counts.GetValueOrDefault(key);
        counts[key] = count?.Window == window ? count with { Taken = count.Taken + 1 } : new Count(window, 1, 0);
      }

      return Verdict.Allowed;
    }
  }

  /// <summary>Forgets every count (tests).</summary>
  public void Clear()
  {
    lock (_taking)
      _counts.Clear();
  }

  private Dictionary<string, Count> CountsOf(Limit limit)
  {
    if (!_counts.TryGetValue(limit, out var counts))
      _counts[limit] = counts = [];
    return counts;
  }

  /// <summary>Whether a new client fits in <paramref name="counts"/>, after dropping the clients of past windows.</summary>
  private static bool Room(Dictionary<string, Count> counts, long window)
  {
    if (counts.Count < MaxClients)
      return true;
    foreach (var (key, count) in counts)
      if (count.Window != window)
        counts.Remove(key);
    return counts.Count < MaxClients;
  }

  /// <summary>One client's (or everyone's) requests in <see cref="Window"/>, and how many were refused there.</summary>
  private sealed record Count(long Window, int Taken, int Refused);
}
