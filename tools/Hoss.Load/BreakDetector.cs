namespace Hoss.Load;

/// <summary>
/// When a ramp (S2, S6) has broken and stops (docs/load-testing.md#scenarios), judged over the last minute's samples. These
/// are where a ramp stops, not pass/fail targets: the baseline comes first and the targets after it.
/// </summary>
public static class BreakDetector
{
  /// <summary>The window each check looks back over.</summary>
  public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

  /// <summary>Calls in the window before an error rate or a p95 means anything.</summary>
  public const int MinCalls = 20;

  /// <summary>More than this share of failed calls (5xx, no answer, a 4xx but 409) is broken.</summary>
  public const double MaxErrorRate = 0.05;

  /// <summary>A p95 over every route above this is broken.</summary>
  public static readonly TimeSpan MaxP95 = TimeSpan.FromSeconds(5);

  /// <summary>Bot moves in the window before their gap means anything (S6).</summary>
  public const int MinBotMoves = 10;

  /// <summary>S6: bot moves whose p95 gap is above twice their longest planned wait mean the bot queue is saturated.</summary>
  public static readonly TimeSpan MaxBotGapP95 = BotMoveTracker.ExpectedMax * 2;

  /// <summary>Why the run broke in the window, or null while it holds.</summary>
  public static string? Broken(LoadScenario scenario, IReadOnlyCollection<Sample> calls, IReadOnlyCollection<Sample> botGaps, int stalledTables)
  => throw new NotImplementedException();
}
