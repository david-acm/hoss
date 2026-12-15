namespace Hoss.Features.Usage;

/// <summary>
/// Caps usage events so a loop or a stranger can't flood the logs: <see cref="PerVisit"/> a minute per visit and
/// <see cref="PerMinute"/> a minute for everyone together, counted in each calendar minute and kept in memory (one app
/// copy, ADR 0006; a restart forgets it). A refused event does not count.
/// </summary>
public sealed class UsageThrottle(TimeProvider clock)
{
  /// <summary>One visit's events a minute: a page load reports every flag once (about a dozen), the lesson a handful.</summary>
  public const int PerVisit = 60;

  /// <summary>Everyone's events a minute.</summary>
  public const int PerMinute = 1200;

  private readonly Lock _taking = new();
  private readonly Dictionary<Guid, int> _visits = [];
  private long _minute = -1;
  private int _all;

  /// <summary>Counts one event of <paramref name="visit"/> now; false when the visit or everyone is over the limit.</summary>
  public bool TryTake(Guid visit)
  {
    var minute = clock.GetUtcNow().ToUnixTimeSeconds() / 60;
    lock (_taking)
    {
      if (minute != _minute)
      {
        _minute = minute;
        _all = 0;
        _visits.Clear();
      }

      var sent = _visits.GetValueOrDefault(visit);
      if (sent >= PerVisit || _all >= PerMinute)
        return false;
      _visits[visit] = sent + 1;
      _all++;
      return true;
    }
  }
}
