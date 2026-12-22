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
  => throw new NotImplementedException();

  /// <summary>Whether a ramp's run stops itself when it breaks (S2 on errors or latency, S6 on late bots).</summary>
  public static bool StopsOnBreak(LoadScenario scenario) => throw new NotImplementedException();
}
