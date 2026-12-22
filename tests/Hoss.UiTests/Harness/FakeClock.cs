namespace Hoss.UiTests.Harness;

/// <summary>
/// A clock that only moves when a test says so. Timers (and so <c>Task.Delay(…, clock)</c>) fire once
/// <see cref="Advance"/> passes their due time.
/// </summary>
public sealed class FakeClock : TimeProvider
{
  private readonly List<Timer> _timers = [];
  private DateTimeOffset _now = new(2026, 12, 12, 20, 0, 0, TimeSpan.Zero);

  public override DateTimeOffset GetUtcNow() => _now;

  /// <summary>The device's time zone: UTC, so a test's local time is the same on every machine.</summary>
  public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

  /// <summary>Whether a timer (a <c>Task.Delay</c>) is waiting for the clock to move.</summary>
  public bool Waiting
  {
    get
    {
      lock (_timers)
        return _timers.Any(t => t.Due is not null);
    }
  }

  private readonly List<(DateTimeOffset At, TaskCompletionSource Set)> _awaited = [];

  /// <summary>
  /// Completes once a timer is due at <paramref name="at"/> (set already, or set later): the page has started a wait that
  /// runs on its own time, off a timer's continuation, so a test can move the clock only once that wait exists.
  /// </summary>
  public Task TimerDueAt(DateTimeOffset at)
  {
    lock (_timers)
    {
      if (_timers.Any(t => t.Due == at))
        return Task.CompletedTask;
      var set = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      _awaited.Add((at, set));
      return set.Task;
    }
  }

  public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
  {
    var timer = new Timer(this, callback, state);
    timer.Change(dueTime, period);
    return timer;
  }

  public void Advance(TimeSpan by)
  {
    _now += by;
    List<Timer> due;
    lock (_timers)
      due = [.. _timers.Where(t => t.Due is { } at && at <= _now)];
    foreach (var timer in due)
      timer.Fire();
  }

  private sealed class Timer(FakeClock clock, TimerCallback callback, object? state) : ITimer
  {
    public DateTimeOffset? Due { get; private set; }

    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
      lock (clock._timers)
      {
        Due = dueTime == Timeout.InfiniteTimeSpan ? null : clock._now + dueTime;
        if (!clock._timers.Contains(this))
          clock._timers.Add(this);
        foreach (var awaited in clock._awaited.Where(a => a.At == Due).ToList())
        {
          clock._awaited.Remove(awaited);
          awaited.Set.SetResult();
        }
      }
      return true;
    }

    public void Fire()
    {
      Due = null;
      callback(state);
    }

    public void Dispose()
    {
      lock (clock._timers)
        clock._timers.Remove(this);
    }

    public ValueTask DisposeAsync()
    {
      Dispose();
      return ValueTask.CompletedTask;
    }
  }
}
