using Microsoft.AspNetCore.Builder;

namespace Hoss.RateLimits;

/// <summary>
/// The rate limits on the wire (docs/decisions/0011-rate-limits.md): each limited request takes from the
/// <see cref="RequestBudget"/>. Over a limit, with the <c>RateLimits</c> flag on, it answers <b>429</b> with a
/// <c>TooManyRequests</c> ProblemDetails and <c>Retry-After</c>; with the flag off (the default) it goes through and the
/// first refusal per limit, client and window is logged, so the limits can be tuned before they bite.
/// </summary>
public static class RateLimiting
{
  /// <summary>The log category of the refusal lines.</summary>
  public const string Category = "Hoss.RateLimits";

  public static IApplicationBuilder UseHossRateLimits(this IApplicationBuilder app) => throw new NotImplementedException();
}
