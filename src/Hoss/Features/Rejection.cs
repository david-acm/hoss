using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;

namespace Hoss.Features;

/// <summary>
/// Validation-as-events at the HTTP edge: the first <see cref="IHossError"/> becomes a 400, and one structured
/// log line names the rule it broke (<c>RuleBroken</c>, <c>GameId</c>; docs/telemetry.md). A class rather than
/// a static class only so it can be the endpoints' <c>ILogger&lt;Rejection&gt;</c> category.
/// </summary>
public sealed partial class Rejection
{
  private Rejection() { }

  public static ProblemHttpResult? From(IReadOnlyList<object> events, int gameId, ILogger<Rejection> log)
  {
    if (events.OfType<IHossError>().FirstOrDefault() is not { } error)
      return null;

    Rejected(log, gameId, error.GetType().Name);
    return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: error.GetType().Name, detail: error.ToString());
  }

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: command rejected, {RuleBroken}")]
  private static partial void Rejected(ILogger logger, int gameId, string ruleBroken);
}
