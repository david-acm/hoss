using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Hoss.Domain;
using Hoss.Realtime;
using Hoss.Telemetry;
using Hoss.Web;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;

namespace Hoss.WebTests.Telemetry;

/// <summary>
/// What a load test reads besides its own timings (docs/telemetry.md#during-a-load-test): the game hub's live connections,
/// the bots' queue wait and lateness on the real host, and ASP.NET Core's own server meters exported with them.
/// </summary>
public class LoadMetricsShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private static readonly string[] LatenessTags = ["bot_level", "stage", "stale"];

  [Theory]
  [InlineData("Microsoft.AspNetCore.Hosting", "http.server.active_requests")]
  [InlineData("Microsoft.AspNetCore.Server.Kestrel", "kestrel.active_connections")]
  [InlineData("Microsoft.AspNetCore.Http.Connections", "signalr.server.active_connections")]
  [InlineData("Hoss.Gameplay", "hoss.hub.connections")]
  public void Export_the_meter_when_a_connection_string_is_set(string meterName, string instrumentName)
  {
    var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
      [Hoss.Web.Telemetry.ConnectionStringKey] = "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=https://127.0.0.1:9/",
    }).Build();

    using var provider = new ServiceCollection().AddLogging().AddHossTelemetry(configuration).BuildServiceProvider();
    provider.GetRequiredService<MeterProvider>().Should().NotBeNull();

    using var meter = new Meter(meterName);
    meter.CreateUpDownCounter<long>(instrumentName).Enabled.Should().BeTrue($"AddHossTelemetry must subscribe to Meter(\"{meterName}\")");
  }

  /// <summary>
  /// Hoss doesn't count Wolverine's stored messages (CritterStack), and Wolverine still offers the counts, always 0: sent,
  /// they would say "nothing waits" during a pile-up. Its other metrics stay.
  /// </summary>
  [Theory]
  [InlineData("wolverine.inbox.count", false)]
  [InlineData("wolverine.outbox.count", false)]
  [InlineData("wolverine.scheduled.count", false)]
  [InlineData("wolverine.execution.time", true)]
  public void Leave_out_the_message_counts_nobody_takes(string instrumentName, bool exported)
  {
    var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
      [Hoss.Web.Telemetry.ConnectionStringKey] = "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=https://127.0.0.1:9/",
    }).Build();

    using var provider = new ServiceCollection().AddLogging().AddHossTelemetry(configuration).BuildServiceProvider();
    provider.GetRequiredService<MeterProvider>().Should().NotBeNull();

    using var meter = new Meter("Wolverine");
    meter.CreateObservableGauge(instrumentName, () => 0).Enabled.Should().Be(exported);
  }

  [Fact]
  public async Task Count_a_game_hub_connection_while_it_is_open()
  {
    var metrics = Host.Services.GetRequiredService<HubMetrics>();
    var before = metrics.Connections;

    var connection = new HubConnectionBuilder()
      .WithUrl(new Uri(Host.Server.BaseAddress, "hubs/game"), options =>
      {
        options.HttpMessageHandlerFactory = _ => Host.Server.CreateHandler();
        options.Transports = HttpTransportType.LongPolling;
      })
      .Build();
    await connection.StartAsync();
    await connection.InvokeAsync(nameof(GameHub.JoinGame), 4242);   // a round trip: the hub has run OnConnectedAsync

    metrics.Connections.Should().Be(before + 1);

    await connection.DisposeAsync();
    (await Eventually(() => metrics.Connections == before)).Should().BeTrue("the hub counts the connection off when it closes");
  }

  [Fact]
  public async Task Time_a_bots_queue_wait_and_lateness_on_the_real_host()
  {
    using var captured = new Recorded(Host.Services.GetRequiredService<BotMetrics>().Meter);

    var (gameId, ann, bob, cid, _) = await Host.ReadyTableAsync();
    await Host.LeaveAsync(gameId, cid.PlayerId);
    await Host.ReplaceWithBotAsync(gameId, ann.PlayerId, cid.Seat, BotLevel.Medium);
    await Host.DealAsync(gameId, bob.PlayerId);   // Cid, now a Medium bot, bids first: the tracked deal waits for it

    var all = captured.All;
    all.Should().Contain(m => m.Name == BotMetrics.QueueWaitName && m.Tag("message") == "game_changed" && m.Value >= 0);
    all.Should().Contain(m => m.Name == BotMetrics.QueueWaitName && m.Tag("message") == "bot_turn" && m.Value >= 0);
    all.Should().Contain(m => m.Name == BotMetrics.LatenessName && m.Tag("bot_level") == "medium" && m.Tag("stage") == "bidding"
      && m.Tag("stale") == "false" && m.Value >= 0);
    all.Where(m => m.Name == BotMetrics.LatenessName).Should().OnlyContain(m => m.Tags.Keys.All(LatenessTags.Contains),
      "lateness carries only fixed low-cardinality tags, never a game, seat or player");
    all.Should().OnlyContain(m => m.Unit == "ms");
  }

  /// <summary>Polls (never sleeps a fixed time) until <paramref name="condition"/> holds, for up to 10 s.</summary>
  private static async Task<bool> Eventually(Func<bool> condition)
  {
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    while (!condition())
    {
      if (timeout.IsCancellationRequested)
        return false;
      await Task.Delay(TimeSpan.FromMilliseconds(20), CancellationToken.None);
    }
    return true;
  }

  private sealed record Measurement(string Name, double Value, string? Unit, IReadOnlyDictionary<string, string?> Tags)
  {
    public string? Tag(string key) => Tags.TryGetValue(key, out var value) ? value : null;
  }

  /// <summary>The measurements of this host's own meter instance only (other collections' hosts run in parallel).</summary>
  private sealed class Recorded : IDisposable
  {
    private readonly MeterListener _listener = new();
    private readonly ConcurrentQueue<Measurement> _measurements = new();

    public Recorded(Meter meter)
    {
      _listener.InstrumentPublished = (instrument, listener) =>
      {
        if (ReferenceEquals(instrument.Meter, meter))
          listener.EnableMeasurementEvents(instrument);
      };
      _listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) =>
      {
        var dict = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var tag in tags)
          dict[tag.Key] = tag.Value?.ToString();
        _measurements.Enqueue(new Measurement(instrument.Name, value, instrument.Unit, dict));
      });
      _listener.Start();
    }

    public IReadOnlyList<Measurement> All => [.. _measurements];

    public void Dispose() => _listener.Dispose();
  }
}
