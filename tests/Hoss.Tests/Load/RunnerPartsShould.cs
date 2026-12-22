using Hoss.Load;

namespace Hoss.Tests.Load;

public class RunnerPartsShould
{
  [Theory]
  [InlineData("POST", "http://h/api/games/4242/players/2/cards", "POST /api/games/{id}/players/{playerId}/cards")]
  [InlineData("GET", "http://h/api/games/4242?playerId=3", "GET /api/games/{id}")]
  [InlineData("POST", "http://h/api/games/4242/players", "POST /api/games/{id}/players")]
  [InlineData("POST", "http://h/api/games/with-bots", "POST /api/games/with-bots")]
  [InlineData("POST", "http://h/hubs/game/negotiate?negotiateVersion=1", "POST /hubs/game/negotiate")]
  [InlineData("POST", "api/games/7/hands", "POST /api/games/{id}/hands")]
  public void Name_a_call_by_its_route(string method, string uri, string route) =>
    MeasuringHandler.RouteOf(new HttpMethod(method), new Uri(uri, UriKind.RelativeOrAbsolute)).Should().Be(route);

  [Theory]
  [InlineData(200, false)]
  [InlineData(409, false)]
  [InlineData(400, true)]
  [InlineData(403, true)]
  [InlineData(429, true)]
  [InlineData(503, true)]
  public void Count_every_failed_answer_but_a_lost_race_as_an_error(int status, bool failed) =>
    MeasuringHandler.Failed(status).Should().Be(failed);

  private static Sample Call(double ms, bool failed = false) => new(ms, failed ? "500" : "200", failed, TimeSpan.Zero);

  [Fact]
  public void Hold_while_calls_are_few_fast_and_working() =>
    BreakDetector.Broken(LoadScenario.S2, [.. Enumerable.Range(0, 100).Select(_ => Call(50))], [], stalledTables: 0).Should().BeNull();

  [Fact]
  public void Break_on_errors_slow_calls_or_a_stalled_table()
  {
    BreakDetector.Broken(LoadScenario.S2, [.. Enumerable.Range(0, 94).Select(_ => Call(50)), .. Enumerable.Range(0, 6).Select(_ => Call(50, failed: true))], [], 0)
      .Should().Contain("6 of 100 calls failed");
    BreakDetector.Broken(LoadScenario.S2, [.. Enumerable.Range(0, 90).Select(_ => Call(50)), .. Enumerable.Range(0, 10).Select(_ => Call(6000))], [], 0)
      .Should().Contain("p95");
    BreakDetector.Broken(LoadScenario.S2, [], [], stalledTables: 1).Should().Contain("stalled");
  }

  [Fact]
  public void Judge_nothing_on_too_few_calls() =>
    BreakDetector.Broken(LoadScenario.S2, [.. Enumerable.Range(0, 19).Select(_ => Call(9000, failed: true))], [], 0).Should().BeNull();

  [Fact]
  public void Break_a_bot_heavy_run_once_bot_moves_come_late()
  {
    Sample[] late = [.. Enumerable.Range(0, 20).Select(_ => Call(3500))];

    BreakDetector.Broken(LoadScenario.S6, [], late, 0).Should().Contain("bot queue is saturated");
    BreakDetector.Broken(LoadScenario.S2, [], late, 0).Should().BeNull();
    BreakDetector.Broken(LoadScenario.S6, [], [.. Enumerable.Range(0, 20).Select(_ => Call(1450))], 0).Should().BeNull();
  }

  [Fact]
  public async Task Record_a_step_s_outcome_and_a_cancelled_step_as_no_failure()
  {
    var measurements = new Measurements(TimeProvider.System);

    (await Timed.StepAsync(measurements, TimeProvider.System, "bid", () => Task.FromResult(true))).Should().BeTrue();
    (await Timed.StepAsync(measurements, TimeProvider.System, "bid", () => Task.FromResult(false))).Should().BeFalse();
    var cancelled = () => Timed.StepAsync(measurements, TimeProvider.System, "bid", () => Task.FromCanceled<bool>(new CancellationToken(true)));
    await cancelled.Should().ThrowAsync<OperationCanceledException>();

    measurements.WithPrefix(Measurements.Step)["bid"].Select(s => (s.Outcome, s.Failed))
      .Should().Equal(("ok", false), ("failed", true), ("cancelled", false));
  }
}
