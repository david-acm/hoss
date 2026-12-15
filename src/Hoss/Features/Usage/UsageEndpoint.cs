using Hoss.Telemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Wolverine.Http;

namespace Hoss.Features.Usage;

public static class UsageEndpoint
{
  /// <summary>
  /// A usage event from the UI (docs/telemetry.md): logged as one structured line, never stored, no seat token. 400 for
  /// anything off the fixed list; 429 past the limit (<see cref="UsageThrottle"/>); otherwise 204.
  /// </summary>
  [WolverinePost(SendUsage.Route)]
  public static Results<NoContent, ProblemHttpResult> Post(SendUsage usage, UsageThrottle throttle, ILogger<UsageLog> log)
  {
    if (!UsageRules.Accepts(usage))
      return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: ProblemTitles.UnknownUsageEvent);
    if (!throttle.TryTake(usage.VisitId))
      return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests, title: ProblemTitles.TooManyUsageEvents);

    UsageLog.Write(log, usage);
    return TypedResults.NoContent();
  }
}
