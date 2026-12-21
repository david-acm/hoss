using Hoss.Telemetry;
using static Hoss.Tests.Telemetry.BotMetricsShould;

namespace Hoss.Tests.Telemetry;

/// <summary>The game hub's live connections (docs/telemetry.md#hub-connections): the gauge <c>hoss.hub.connections</c>.</summary>
public class HubMetricsShould
{
  [Fact]
  public void Report_the_connections_open_now()
  {
    using var metrics = new HubMetrics();
    using var capture = new Capture(metrics.Meter);

    metrics.Connected();
    metrics.Connected();
    metrics.Connected();
    metrics.Disconnected();
    capture.Observe();

    var gauge = capture.Single(HubMetrics.ConnectionsName);
    gauge.Value.Should().Be(2);
    gauge.Unit.Should().Be("{connection}");
    gauge.Tags.Should().BeEmpty("one number for the whole hub: no game, seat or connection id");
  }
}
