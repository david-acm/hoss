namespace Hoss.Load;

/// <summary>A stretch of the run holding <paramref name="Tables"/> tables in play for <paramref name="During"/>.</summary>
public sealed record LoadStage(int Tables, TimeSpan During);

/// <summary>
/// How many tables are in play when (docs/load-testing.md#scenarios). S1 holds <see cref="LoadOptions.Tables"/> for the
/// whole run. S2 and S6 start with that many and add <see cref="LoadOptions.RampPerMinute"/> at the start of each minute,
/// for at most <see cref="LoadOptions.Duration"/>; the run stops earlier once <see cref="BreakDetector"/> says it broke.
/// A table that finishes its game is replaced by a new one, so the count holds.
/// </summary>
public static class LoadPlan
{
  public static IReadOnlyList<LoadStage> For(LoadOptions options)
  {
    if (options.Scenario == LoadScenario.S1 || options.RampPerMinute == 0)
      return [new LoadStage(options.Tables, options.Duration)];

    var stages = new List<LoadStage>();
    var left = options.Duration;
    for (var minute = 0; left > TimeSpan.Zero; minute++)
    {
      var during = left < TimeSpan.FromMinutes(1) ? left : TimeSpan.FromMinutes(1);
      stages.Add(new LoadStage(options.Tables + options.RampPerMinute * minute, during));
      left -= during;
    }

    return stages;
  }

  /// <summary>Whether a ramp's run stops itself when it breaks (S2 on errors or latency, S6 on late bots).</summary>
  public static bool StopsOnBreak(LoadScenario scenario) => scenario is LoadScenario.S2 or LoadScenario.S6;
}
