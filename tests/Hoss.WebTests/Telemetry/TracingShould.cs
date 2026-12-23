using System.Collections.Concurrent;
using System.Diagnostics;
using Hoss.Domain;
using Hoss.Features.Usage;
using Hoss.Web;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Hoss.WebTests.Telemetry;

/// <summary>
/// What the request spans carry (docs/telemetry.md): the game's code and the visit, so one game's or one visit's traces
/// can be found; and which long-lived connections are left out.
/// </summary>
public class TracingShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Tag_a_request_span_with_its_game_and_its_visit()
  {
    var gameId = await Host.CreateGameAsync();
    var visit = Guid.NewGuid();
    using var spans = new Spans("Microsoft.AspNetCore");

    await Host.Scenario(s =>
    {
      s.WithRequestHeader(Visit.Header, visit.ToString());
      s.Get.Url($"/api/games/{gameId}");
      s.StatusCodeShouldBeOk();
    });

    var span = spans.Stopped.Should().ContainSingle(a => a.GetTagItem("hoss.visit_id") as string == visit.ToString()).Subject;
    span.GetTagItem("hoss.game_id").Should().Be(gameId.ToString());
    span.GetTagItem("microsoft.session.id").Should().Be(visit.ToString());
  }

  [Fact]
  public async Task Tag_a_request_span_with_the_device_it_came_from_as_its_user()
  {
    var gameId = await Host.CreateGameAsync();
    var visit = Guid.NewGuid();
    var device = Guid.NewGuid();
    using var spans = new Spans("Microsoft.AspNetCore");

    await Host.Scenario(s =>
    {
      s.WithRequestHeader(Visit.Header, visit.ToString());
      s.WithRequestHeader(Device.Header, device.ToString());
      s.Get.Url($"/api/games/{gameId}");
      s.StatusCodeShouldBeOk();
    });

    var span = spans.Stopped.Should().ContainSingle(a => a.GetTagItem("hoss.visit_id") as string == visit.ToString()).Subject;
    span.GetTagItem("enduser.pseudo.id").Should().Be(device.ToString(), "Application Insights reads it as user_Id");
  }

  [Fact]
  public async Task Tag_no_user_on_a_request_without_a_real_device_id()
  {
    var gameId = await Host.CreateGameAsync();
    var visit = Guid.NewGuid();
    using var spans = new Spans("Microsoft.AspNetCore");

    await Host.Scenario(s =>
    {
      s.WithRequestHeader(Visit.Header, visit.ToString());
      s.WithRequestHeader(Device.Header, "Ann's phone");
      s.Get.Url($"/api/games/{gameId}");
      s.StatusCodeShouldBeOk();
    });

    var span = spans.Stopped.Should().ContainSingle(a => a.GetTagItem("hoss.visit_id") as string == visit.ToString()).Subject;
    span.GetTagItem("enduser.pseudo.id").Should().BeNull();
  }

  [Theory]
  [InlineData("/api/games/123456", true)]
  [InlineData("/_blazor", true)]
  [InlineData("/health/ready", false)]
  [InlineData("/hubs/game", false)]
  [InlineData("/hubs/game/negotiate", false)]
  public void Record_every_request_but_the_probes_and_the_game_hub(string path, bool recorded) =>
    Hoss.Web.Telemetry.Records(new PathString(path)).Should().Be(recorded);

  [Fact]
  public void Start_tracing_logs_and_metrics_when_a_connection_string_is_set()
  {
    var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
      [Hoss.Web.Telemetry.ConnectionStringKey] = "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=https://127.0.0.1:9/",
    }).Build();

    using var provider = new ServiceCollection().AddLogging().AddHossTelemetry(configuration).BuildServiceProvider();

    provider.GetService<TracerProvider>().Should().NotBeNull();
    provider.GetService<LoggerProvider>().Should().NotBeNull();
    provider.GetService<MeterProvider>().Should().NotBeNull();
  }

  /// <summary>Every span of one source started while it is open (a process-wide listener: filter on what the test sent).</summary>
  internal sealed class Spans : IDisposable
  {
    private readonly ActivityListener _listener;

    public Spans(params string[] sources)
    {
      _listener = new ActivityListener
      {
        ShouldListenTo = source => sources.Contains(source.Name),
        Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        ActivityStopped = activity => Stopped.Add(activity),
      };
      ActivitySource.AddActivityListener(_listener);
    }

    public ConcurrentBag<Activity> Stopped { get; } = [];

    public void Dispose() => _listener.Dispose();
  }
}
