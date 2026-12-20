using Hoss.Domain;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Polecat;

namespace Hoss.Web;

/// <summary>
/// The Container App's probes and the deploy's readiness gate (ASP.NET Core health checks, shared framework):
/// <c>/health/live</c> runs no check, so it answers while the process does and never wakes the database;
/// <c>/health/ready</c> asks the event store one cheap question. Anonymous, plain text.
/// </summary>
public static class Health
{
  public const string LivePath = "/health/live";
  public const string ReadyPath = "/health/ready";

  private const string Ready = "ready";

  public static IServiceCollection AddHossHealth(this IServiceCollection services)
  {
    // The connection string allows 90 s for a serverless resume; a probe gives up long before that.
    services.AddHealthChecks().AddCheck<EventStoreReachable>("event-store", tags: [Ready], timeout: TimeSpan.FromSeconds(8));
    return services;
  }

  public static WebApplication MapHossHealth(this WebApplication app)
  {
    app.MapHealthChecks(LivePath, new HealthCheckOptions { Predicate = _ => false });
    app.MapHealthChecks(ReadyPath, new HealthCheckOptions { Predicate = check => check.Tags.Contains(Ready) });
    return app;
  }

  /// <summary>Reads the state of a stream that never exists (game codes have six digits): one query on pc_streams.</summary>
  private sealed class EventStoreReachable(IDocumentStore store) : IHealthCheck
  {
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
      // A failure or a timeout throws; the health check service reports it as Unhealthy (503). The read runs on its
      // own task and the probe stops waiting at the check's timeout: against a database that holds the connection open
      // without answering, SqlClient's open blocks (up to Connect Timeout, 90 s in production) and ignores the token,
      // which left the probe unanswered instead of unhealthy (#96).
      await Task.Run(async () =>
      {
        await using var session = store.QuerySession();
        await session.Events.FetchStreamStateAsync(GameId.StreamKeyFor(0), ct);
      }, ct).WaitAsync(ct);
      return HealthCheckResult.Healthy();
    }
  }
}
