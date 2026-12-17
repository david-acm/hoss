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

  /// <summary>
  /// Takes one <paramref name="action"/> for <paramref name="client"/> now, or for the web pages' own calls when it is
  /// null (<see cref="Hoss.Features.RateLimits.RelayKey"/>: the overall limits only).
  /// </summary>
  public Verdict Take(LimitedAction action, string? client) => throw new NotImplementedException(clock.ToString());

  /// <summary>Forgets every count (tests).</summary>
  public void Clear() { }
}
