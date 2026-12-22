using System.Text.Json;
using Hoss.Load;

namespace Hoss.Tests.Load;

public class SummaryShould
{
  private sealed class ManualClock : TimeProvider
  {
    public long Ticks { get; set; }

    public override long GetTimestamp() => Ticks;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
  }

  [Fact]
  public void Take_percentiles_by_nearest_rank()
  {
    double[] samples = [.. Enumerable.Range(1, 100).Select(i => (double)i)];

    SeriesSummary.Percentile(samples, 50).Should().Be(50);
    SeriesSummary.Percentile(samples, 95).Should().Be(95);
    SeriesSummary.Percentile(samples, 99).Should().Be(99);
    SeriesSummary.Percentile([7.04], 99).Should().Be(7);
    SeriesSummary.Percentile([], 50).Should().BeNull();
  }

  [Fact]
  public void Count_the_outcomes_and_errors_of_a_series()
  {
    Sample[] samples =
    [
      new(30, "200", false, TimeSpan.Zero), new(10, "200", false, TimeSpan.Zero), new(20, "409", false, TimeSpan.Zero),
      new(900, "503", true, TimeSpan.Zero), new(5000, "no-answer", true, TimeSpan.Zero),
    ];

    SeriesSummary.From(samples).Should().BeEquivalentTo(new SeriesSummary(5, 2,
      new Dictionary<string, long> { ["200"] = 2, ["409"] = 1, ["503"] = 1, ["no-answer"] = 1 }, 30, 5000, 5000, 5000));
    SeriesSummary.From([]).Should().BeEquivalentTo(new SeriesSummary(0, 0, new Dictionary<string, long>(), null, null, null, null));
  }

  [Fact]
  public void Summarize_routes_steps_hub_pushes_and_bot_moves_by_name()
  {
    var clock = new ManualClock();
    var measurements = new Measurements(clock);
    measurements.Record(Measurements.Route + "GET /api/games/{id}", TimeSpan.FromMilliseconds(12), "200", failed: false);
    measurements.Record(Measurements.Route + "GET /api/games/{id}", TimeSpan.FromMilliseconds(40), "500", failed: true);
    measurements.Record(Measurements.Step + "bid", TimeSpan.FromMilliseconds(25), "ok", failed: false);
    measurements.Record(Measurements.Hub + "connect", TimeSpan.FromMilliseconds(90), "ok", failed: false);
    measurements.Record(Measurements.PushReread, TimeSpan.FromMilliseconds(8), "ok", failed: false);
    measurements.Record(Measurements.BotGap, TimeSpan.FromMilliseconds(1700), "ok", failed: false);
    measurements.Record(Measurements.BotLateness, TimeSpan.FromMilliseconds(200), "ok", failed: false);
    var parameters = new RunParameters("http://localhost:5080/", "S1", "r1", 2, "00:01:00", 0, 0.5, 1, [new LoadStage(2, TimeSpan.FromMinutes(1))],
      DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddMinutes(1), null);

    var summary = RunSummary.From(parameters, measurements, new Dictionary<TableOutcome, long> { [TableOutcome.Stopped] = 2 }, games: 2);

    summary.Routes.Should().ContainKey("GET /api/games/{id}").WhoseValue.Should().Match<SeriesSummary>(s => s.Count == 2 && s.Errors == 1 && s.P99Ms == 40);
    summary.Steps.Should().ContainKey("bid");
    summary.Hub.Should().ContainKey("connect");
    summary.PushToReread.Count.Should().Be(1);
    summary.BotMoves.GapMs.P50Ms.Should().Be(1700);
    summary.BotMoves.LatenessMs.P50Ms.Should().Be(200);
    summary.Tables.Should().Contain(new KeyValuePair<string, long>("Stopped", 2)).And.Contain(new KeyValuePair<string, long>("Stalled", 0));

    using var json = JsonDocument.Parse(summary.ToJson());
    json.RootElement.GetProperty("routes").GetProperty("GET /api/games/{id}").GetProperty("p95Ms").GetDouble().Should().Be(40);
    json.RootElement.GetProperty("parameters").GetProperty("runId").GetString().Should().Be("r1");
    json.RootElement.GetProperty("botMoves").GetProperty("expectedMaxMs").GetDouble().Should().Be(1500);
  }

  [Fact]
  public void Pick_the_samples_of_the_last_window()
  {
    var clock = new ManualClock();
    var measurements = new Measurements(clock);
    measurements.Record(Measurements.Route + "a", TimeSpan.FromMilliseconds(1), "200", failed: false);
    clock.Ticks = TimeSpan.FromMinutes(2).Ticks;
    measurements.Record(Measurements.Route + "b", TimeSpan.FromMilliseconds(2), "200", failed: false);

    measurements.Since(Measurements.Route, TimeSpan.FromMinutes(1)).Should().ContainSingle().Which.Milliseconds.Should().Be(2);
  }
}
