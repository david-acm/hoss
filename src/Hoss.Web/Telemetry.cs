using Azure.Monitor.OpenTelemetry.AspNetCore;
using OpenTelemetry.Instrumentation.AspNetCore;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Hoss.Web;

/// <summary>
/// OpenTelemetry to Application Insights through the Azure Monitor distro — only when
/// <c>APPLICATIONINSIGHTS_CONNECTION_STRING</c> is set (Azure). Without it (local, tests, CI) nothing is
/// registered and the host runs exactly as before. What is collected and how to query it: docs/telemetry.md.
/// </summary>
public static class Telemetry
{
  public const string ConnectionStringKey = "APPLICATIONINSIGHTS_CONNECTION_STRING";

  public static IServiceCollection AddHossTelemetry(this IServiceCollection services, IConfiguration configuration)
  {
    if (configuration[ConnectionStringKey] is not { Length: > 0 } connectionString)
      return services;

    services.AddOpenTelemetry()
      // Requests, HttpClient and SQL client dependencies, logs and standard metrics come with the distro.
      // Traces are rate-limited to its default 5 per second (cost); logs are NOT sampled with them, so every
      // rejected-command and milestone line arrives (volume is capped by the "OpenTelemetry" log levels).
      .UseAzureMonitor(o =>
      {
        o.ConnectionString = connectionString;
        o.EnableTraceBasedLogsSampler = false;
      })
      // The Critter Stack's own spans (Wolverine message handling through the outbox, Polecat sessions) and
      // meters, so an outbox-delivered handler correlates back to the request that appended the events.
      .WithTracing(tracing => tracing.AddSource("Wolverine", "Polecat"))
      .WithMetrics(metrics => metrics.AddMeter("Wolverine", "Polecat"));

    // The Container App's probes call /health/* every 15-30 s: not requests anyone made (Health.cs).
    services.Configure<AspNetCoreTraceInstrumentationOptions>(o =>
    {
      var filter = o.Filter;
      o.Filter = context => !context.Request.Path.StartsWithSegments("/health") && (filter?.Invoke(context) ?? true);
    });

    return services;
  }

  public static bool Records(PathString path) => throw new NotImplementedException();
}
