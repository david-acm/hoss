using System.Diagnostics;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using Hoss.Features.Usage;
using Hoss.Telemetry;
using OpenTelemetry.Instrumentation.AspNetCore;
using OpenTelemetry.Instrumentation.Http;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Wolverine;

namespace Hoss.Web;

/// <summary>
/// OpenTelemetry to Application Insights through the Azure Monitor distro — only when
/// <c>APPLICATIONINSIGHTS_CONNECTION_STRING</c> is set (Azure). Without it (local, tests, CI) nothing is
/// registered and the host runs exactly as before. What is collected and how to query it: docs/telemetry.md.
/// </summary>
public static class Telemetry
{
  public const string ConnectionStringKey = "APPLICATIONINSIGHTS_CONNECTION_STRING";

  /// <summary>Blazor's own tracing and metrics (.NET 10): circuits, page navigations, and the button a click ran.</summary>
  public static readonly string[] BlazorSources = ["Microsoft.AspNetCore.Components", "Microsoft.AspNetCore.Components.Server.Circuits"];

  /// <summary>Blazor's meters (.NET 10).</summary>
  public static readonly string[] BlazorMeters =
    ["Microsoft.AspNetCore.Components", "Microsoft.AspNetCore.Components.Lifecycle", "Microsoft.AspNetCore.Components.Server.Circuits"];

  /// <summary>
  /// ASP.NET Core's own server meters, for a load test (docs/telemetry.md#during-a-load-test): requests in flight and their
  /// duration (<c>Hosting</c>; the distro adds it too), open and queued TCP connections (<c>Kestrel</c>), and SignalR's open
  /// connections and their duration (<c>Http.Connections</c>; the Blazor circuits' and the game hub's together).
  /// </summary>
  public static readonly string[] ServerMeters =
    ["Microsoft.AspNetCore.Hosting", "Microsoft.AspNetCore.Server.Kestrel", "Microsoft.AspNetCore.Http.Connections"];

  /// <summary>
  /// Wolverine's counts of its stored messages. Hoss has it take none (CritterStack), and then it reports 0 for each,
  /// which would read as "nothing waits": they are not sent.
  /// </summary>
  public static readonly string[] CountsNotTaken =
    [MetricsConstants.InboxCount, MetricsConstants.OutboxCount, MetricsConstants.ScheduledCount];

  public static IServiceCollection AddHossTelemetry(this IServiceCollection services, IConfiguration configuration)
  {
    if (configuration[ConnectionStringKey] is not { Length: > 0 } connectionString)
      return services;

    // Milestone lines and usage events become customEvents Hoss.<Name>, with their visit (HossLogProcessor). Registered
    // before the distro so it runs ahead of the exporter's batch processor, which reads the line later on its own thread.
    services.ConfigureOpenTelemetryLoggerProvider(logging => logging.AddProcessor(new HossLogProcessor()));
    // The background database polling is left out, ahead of the exporter for the same reason.
    services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddProcessor(new BackgroundSqlProcessor()));

    // Wolverine's message counts, which Hoss doesn't take, are left out too (docs/telemetry.md#waiting-messages).
    services.ConfigureOpenTelemetryMeterProvider(metrics =>
    {
      foreach (var count in CountsNotTaken)
        metrics.AddView(count, MetricStreamConfiguration.Drop);
    });

    services.AddOpenTelemetry()
      // Requests, HttpClient and SQL client dependencies, logs and standard metrics come with the distro.
      // Traces are rate-limited to its default 5 per second (cost); logs are NOT sampled with them, so every
      // rejected-command and milestone line arrives (volume is capped by the "OpenTelemetry" log levels).
      .UseAzureMonitor(o =>
      {
        o.ConnectionString = connectionString;
        o.EnableTraceBasedLogsSampler = false;
        // Live Metrics asks Azure every 5 s whether someone is watching, day and night (docs/telemetry.md#a-quiet-server).
        // Read when the host is built, with the App Configuration store in the configuration by then.
        o.EnableLiveMetrics = !QuietServer.IsOn(configuration);
      })
      // The Critter Stack's own spans (Wolverine message handling through the outbox, Polecat sessions) and
      // meters, so an outbox-delivered handler correlates back to the request that appended the events. Blazor's
      // spans make a click (HandleEvent) the root of the API call it makes; the UI's own source re-reads a game under
      // the move's traceparent from the GameChanged push (GameHubClient).
      .WithTracing(tracing => tracing.AddSource("Wolverine", "Polecat", Ui.GameHubClient.TraceSource).AddSource(BlazorSources))
      // Hoss.Gameplay: turn duration, bot lateness and queue wait, the game hub's connections (TurnMetrics, BotMetrics,
      // HubMetrics).
      .WithMetrics(metrics => metrics.AddMeter("Wolverine", "Polecat", TurnMetrics.MeterName).AddMeter(BlazorMeters).AddMeter(ServerMeters));

    services.Configure<AspNetCoreTraceInstrumentationOptions>(o =>
    {
      var filter = o.Filter;
      o.Filter = context => Records(context.Request.Path) && (filter?.Invoke(context) ?? true);
    });
    // The host's own hub client (Blazor Server) negotiates with /hubs/game over HTTP: the same noise from the other side.
    services.Configure<HttpClientTraceInstrumentationOptions>(o =>
    {
      var filter = o.FilterHttpRequestMessage;
      o.FilterHttpRequestMessage = request =>
        (request.RequestUri is not { } uri || Records(new PathString(uri.AbsolutePath))) && (filter?.Invoke(request) ?? true);
    });

    return services;
  }

  /// <summary>
  /// Whether a request to <paramref name="path"/> is recorded. Not the Container App's probes (<c>/health/*</c>, every
  /// 15-30 s, not requests anyone made), nor the game hub (<c>/hubs/*</c>: a negotiate and a websocket "request" lasting
  /// the whole game, the host's own Blazor circuits included). The Blazor circuit (<c>/_blazor</c>) stays: Blazor decides
  /// whether to record a click's span from that request's span, so dropping it would drop the clicks too.
  /// </summary>
  public static bool Records(PathString path) =>
    !path.StartsWithSegments("/health") && !path.StartsWithSegments("/hubs");

  /// <summary>
  /// Runs every request in the visit its <c>X-Hoss-Visit</c> header names and from the device its <c>X-Hoss-Device</c> names
  /// (<see cref="VisitScope"/>, so its milestone lines carry them) and tags its span with the visit (the session), the device
  /// (the user) and the game's code from the route, when there is a span (docs/telemetry.md).
  /// </summary>
  public static IApplicationBuilder UseHossVisits(this IApplicationBuilder app) =>
    app.Use(async (context, next) =>
    {
      var visit = Visit.Parse(context.Request.Headers[Visit.Header]);
      var device = Device.Parse(context.Request.Headers[Device.Header]);
      if (Activity.Current is { } span)
      {
        if (visit is { } id)
          span.SetTag(Tags.VisitId, id.ToString()).SetTag(Tags.SessionId, id.ToString());
        if (device is { } user)
          span.SetTag(Tags.UserId, user.ToString());
        if (context.Request.RouteValues.TryGetValue("gameId", out var gameId) && gameId is not null)
          span.SetTag(Tags.GameId, gameId.ToString());
      }

      using (VisitScope.Begin(visit, device))
        await next(context);
    });
}
