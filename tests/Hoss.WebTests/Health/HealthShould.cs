using Hoss.WebTests.Harness;

namespace Hoss.WebTests.Health;

/// <summary>
/// The Container App's probes and the deploy's readiness gate: live says the process answers (no database),
/// ready says the event store can be reached. Both anonymous, plain text.
/// </summary>
public class HealthShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Answer_live_while_the_process_is_up()
  {
    var result = await Host.Scenario(s =>
    {
      s.Get.Url("/health/live");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsTextAsync()).Should().Be("Healthy");
  }

  [Fact]
  public async Task Answer_ready_once_the_event_store_can_be_reached()
  {
    var result = await Host.Scenario(s =>
    {
      s.Get.Url("/health/ready");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsTextAsync()).Should().Be("Healthy");
  }
}
