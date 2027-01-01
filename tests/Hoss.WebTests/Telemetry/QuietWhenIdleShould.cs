using Azure.Monitor.OpenTelemetry.AspNetCore;
using Hoss.Web;
using Hoss.WebTests.Harness;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolverine.Runtime;

namespace Hoss.WebTests.Telemetry;

/// <summary>
/// What a server nobody plays on asks of the network (docs/telemetry.md#a-quiet-server): Azure bills it at the idle rate only
/// while it receives under 1,000 bytes a second.
/// </summary>
public class QuietWhenIdleShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public void Look_for_stored_messages_less_often_than_wolverine_does_by_itself()
  {
    var durability = Host.Services.GetRequiredService<IWolverineRuntime>().Options.Durability;

    durability.ScheduledJobPollingTime.Should().Be(TimeSpan.FromSeconds(10));
    durability.NodeReassignmentPollingTime.Should().Be(TimeSpan.FromSeconds(30));
    durability.OrphanedMessageSweepPollingTime.Should().Be(TimeSpan.FromSeconds(30));
  }

  [Fact]
  public void Pick_up_a_lost_message_within_a_minute()
  {
    var durability = Host.Services.GetRequiredService<IWolverineRuntime>().Options.Durability;

    // Old enough to count as lost, the look that releases it, and the next look at the latest, which hands it out.
    (durability.InboxStaleTime + 2 * durability.ScheduledJobPollingTime)
      .Should().BeLessThan(TimeSpan.FromMinutes(1), "a table waits that long for its next bot after a save that looked failed");
  }

  [Fact]
  public void Keep_no_live_metrics_connection()
  {
    var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
      [Hoss.Web.Telemetry.ConnectionStringKey] = "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=https://127.0.0.1:9/",
    }).Build();
    using var provider = new ServiceCollection().AddLogging().AddHossTelemetry(configuration).BuildServiceProvider();

    provider.GetRequiredService<IOptions<AzureMonitorOptions>>().Value.EnableLiveMetrics
      .Should().BeFalse("it asks Azure every 5 s whether someone is watching");
  }
}
