using System.Collections.Concurrent;

namespace Hoss.Load;

/// <summary>
/// One kind of thing measured (a route, a step, the hub connect, a push's re-read): how many, how many failed, the status
/// of each answer, and the percentiles of the time each took.
/// </summary>
public sealed record SeriesSummary(
  long Count,
  long Errors,
  IReadOnlyDictionary<string, long> Outcomes,
  double? P50Ms,
  double? P95Ms,
  double? P99Ms,
  double? MaxMs)
{
  /// <summary>
  /// Summarizes the samples: percentiles by nearest rank over every sample (the runner keeps them all; no sampling),
  /// rounded to 0.1 ms. No samples: no percentiles.
  /// </summary>
  public static SeriesSummary From(IReadOnlyCollection<Sample> samples)
  {
    var sorted = samples.Select(s => s.Milliseconds).Order().ToArray();
    var outcomes = samples.GroupBy(s => s.Outcome).OrderBy(g => g.Key, StringComparer.Ordinal)
      .ToDictionary(g => g.Key, g => (long)g.LongCount(), StringComparer.Ordinal);
    return new SeriesSummary(
      sorted.Length,
      samples.LongCount(s => s.Failed),
      outcomes,
      Percentile(sorted, 50),
      Percentile(sorted, 95),
      Percentile(sorted, 99),
      sorted.Length == 0 ? null : Math.Round(sorted[^1], 1));
  }

  /// <summary>The nearest-rank percentile of ascending <paramref name="sorted"/>: the smallest sample with p% at or below it.</summary>
  public static double? Percentile(IReadOnlyList<double> sorted, double p)
  {
    if (sorted.Count == 0)
      return null;
    var rank = (int)Math.Ceiling(p / 100 * sorted.Count);
    return Math.Round(sorted[Math.Clamp(rank, 1, sorted.Count) - 1], 1);
  }
}

/// <summary>One measured thing: how long it took, how it ended (an HTTP status, <c>ok</c>, <c>no-answer</c>, ...), failed or not.</summary>
public readonly record struct Sample(double Milliseconds, string Outcome, bool Failed, TimeSpan At);

/// <summary>Everything a run measured, by series name; thread-safe (players record from their own tasks and hub threads).</summary>
public sealed class Measurements(TimeProvider clock)
{
  private readonly long _start = clock.GetTimestamp();
  private readonly ConcurrentDictionary<string, ConcurrentQueue<Sample>> _series = new(StringComparer.Ordinal);

  /// <summary>The time since the run started.</summary>
  public TimeSpan Now => clock.GetElapsedTime(_start);

  public void Record(string series, TimeSpan took, string outcome, bool failed) =>
    _series.GetOrAdd(series, _ => new()).Enqueue(new Sample(took.TotalMilliseconds, outcome, failed, Now));

  /// <summary>The series whose name starts with <paramref name="prefix"/>, keyed by the rest of the name.</summary>
  public IReadOnlyDictionary<string, IReadOnlyCollection<Sample>> WithPrefix(string prefix) =>
    _series.Where(s => s.Key.StartsWith(prefix, StringComparison.Ordinal))
      .OrderBy(s => s.Key, StringComparer.Ordinal)
      .ToDictionary(s => s.Key[prefix.Length..], s => (IReadOnlyCollection<Sample>)s.Value.ToArray(), StringComparer.Ordinal);

  /// <summary>The samples of one series recorded at or after <paramref name="since"/>.</summary>
  public IReadOnlyCollection<Sample> Since(string prefix, TimeSpan since) =>
    [.. _series.Where(s => s.Key.StartsWith(prefix, StringComparison.Ordinal)).SelectMany(s => s.Value).Where(s => s.At >= since)];

  public const string Route = "route:";
  public const string Step = "step:";
  public const string Hub = "hub:";
  public const string PushReread = "push-reread";
  public const string BotGap = "bot-gap";
  public const string BotLateness = "bot-lateness";
}
