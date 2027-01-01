using System.Data.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hoss.Features;

/// <summary>
/// A database fault on an API call is the server's passing trouble, not a bug (#96): SQL Server unreachable, a commit
/// that failed, a serverless database still resuming. The call answers <b>503</b> with a <c>DatabaseUnavailable</c>
/// ProblemDetails and <c>Retry-After</c>, so the page says "try again" rather than "something went wrong". A command
/// commits in one transaction (the events, the snapshot and the outbox together), so a fault before or in the commit
/// leaves nothing written or announced; the player's retry is judged afresh by the decider against the stream as it is,
/// including a commit that landed but whose answer was lost (what that one announces follows within a minute:
/// <c>InboxStaleTime</c> in <c>CritterStack</c>). A class rather than a static class only so it can be the <c>ILogger&lt;DatabaseUnavailable&gt;</c> category.
/// </summary>
public sealed partial class DatabaseUnavailable
{
  private DatabaseUnavailable() { }

  /// <summary>The ProblemDetails title the page maps to its own words.</summary>
  public const string Title = ProblemTitles.DatabaseUnavailable;

  /// <summary>Seconds the client is told to wait before trying again.</summary>
  public const int RetryAfterSeconds = 5;

  /// <summary>Wraps every <c>/api</c> call: a database exception that escapes it becomes the 503.</summary>
  public static IApplicationBuilder Guard(IApplicationBuilder app) => app.Use(async (context, next) =>
  {
    if (!context.Request.Path.StartsWithSegments("/api"))
    {
      await next(context);
      return;
    }

    try
    {
      await next(context);
    }
    catch (Exception ex) when (IsDatabaseFault(ex) && !context.Response.HasStarted)
    {
      Failed(context.RequestServices.GetRequiredService<ILogger<DatabaseUnavailable>>(), ex, context.Request.Method, context.Request.Path.Value ?? "");
      context.Response.Clear();
      context.Response.Headers.RetryAfter = RetryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
      await TypedResults.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: Title,
        detail: "The game's database did not answer. Try again in a moment.").ExecuteAsync(context);
    }
  });

  /// <summary>A <see cref="DbException"/> (SqlException included) anywhere in the chain.</summary>
  public static bool IsDatabaseFault(Exception? ex)
  {
    for (; ex is not null; ex = ex.InnerException)
      if (ex is DbException)
        return true;
    return false;
  }

  [LoggerMessage(Level = LogLevel.Warning, Message = "Database unavailable on {Method} {Path}: answered 503")]
  private static partial void Failed(ILogger logger, Exception exception, string method, string path);
}
