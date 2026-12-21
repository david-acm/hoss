using System.Diagnostics.Metrics;

namespace Hoss.Telemetry;

/// <summary>
/// The game hub's live connections (docs/telemetry.md#hub-connections): the gauge <c>hoss.hub.connections</c> on
/// <see cref="TurnMetrics.MeterName"/>, counted by <c>GameHub.OnConnectedAsync</c>/<c>OnDisconnectedAsync</c>. One per
/// open table page (the Blazor circuit's own hub client, or the iOS app's). No tags. ASP.NET Core's own
/// <c>signalr.server.active_connections</c> counts the Blazor circuits' connections too, so it cannot tell them apart.
/// </summary>
public sealed class HubMetrics : IDisposable
{
  public const string ConnectionsName = "hoss.hub.connections";
  public const string Unit = "{connection}";

  private long _connections;

  public HubMetrics() =>
    Meter.CreateObservableGauge(ConnectionsName, () => Connections, Unit, "Connections open to the game hub (/hubs/game).");

  /// <summary>The meter the gauge is on (named <see cref="TurnMetrics.MeterName"/>); the tests listen to this one.</summary>
  public Meter Meter { get; } = new(TurnMetrics.MeterName);

  /// <summary>The connections open now.</summary>
  public long Connections => Interlocked.Read(ref _connections);

  public void Connected() => Interlocked.Increment(ref _connections);

  public void Disconnected() => Interlocked.Decrement(ref _connections);

  public void Dispose() => Meter.Dispose();
}
