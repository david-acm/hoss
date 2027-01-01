using Azure.Monitor.OpenTelemetry.AspNetCore;
using Hoss.Web;
using Hoss.WebTests.Harness;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wolverine;
using Wolverine.Runtime;

namespace Hoss.WebTests.Telemetry;

/// <summary>
/// What a server nobody plays on asks of the network (docs/telemetry.md#a-quiet-server): Azure bills it at the idle rate only
/// while it receives under 1,000 bytes a second. <c>Hoss:QuietServer</c> = false is the way back, read as the server starts.
/// </summary>
public class QuietWhenIdleShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public void Look_for_stored_messages_less_often_than_wolverine_does_by_itself()
  {
    var durability = Host.Services.GetRequiredService<IWolverineRuntime>().Options.Durability;

    durability.ScheduledJobPollingTime.Should().Be(TimeSpan.FromSeconds(10));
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

  [Theory]
  [InlineData(null, true, false)]
  [InlineData("", true, false)]
  [InlineData("true", true, false)]
  [InlineData("false", false, false)]
  [InlineData("False", false, false)]
  [InlineData("off", true, true)]   // a typing mistake changes nothing, and is said
  public void Go_back_to_wolverines_own_timings_when_the_setting_is_false(string? written, bool quiet, bool warned)
  {
    var log = new Lines();
    var wolverine = new WolverineOptions().Durability;
    var options = new WolverineOptions();

    new QuietServer(Settings(written), log).Configure(options);

    options.Durability.ScheduledJobPollingTime.Should().Be(quiet ? QuietServer.StoredMessagesPoll : wolverine.ScheduledJobPollingTime);
    options.Durability.OrphanedMessageSweepPollingTime.Should().Be(quiet ? QuietServer.StoppedServersPoll : wolverine.OrphanedMessageSweepPollingTime);
    log.Written.Should().ContainSingle("the log says what the server started with").Which.Level
      .Should().Be(warned ? LogLevel.Warning : LogLevel.Information);
  }

  [Fact]
  public void Read_the_setting_from_a_store_that_joins_the_configuration_last()
  {
    // As in Program: AddHoss comes before the store.
    var configuration = new ConfigurationManager();
    var services = new ServiceCollection().AddLogging().AddSingleton<IConfiguration>(configuration)
      .AddHoss("Server=never-connected;Database=none;Integrated Security=true;Encrypt=True");
    configuration[QuietServer.Key] = "false";
    using var provider = services.BuildServiceProvider();
    var options = new WolverineOptions();

    foreach (var extension in provider.GetServices<IWolverineExtension>().OfType<QuietServer>())
      extension.Configure(options);

    options.Durability.ScheduledJobPollingTime.Should().Be(new WolverineOptions().Durability.ScheduledJobPollingTime);
    provider.GetServices<IWolverineExtension>().OfType<QuietServer>().Should().ContainSingle("Wolverine runs it as the host starts");
  }

  [Theory]
  [InlineData(null, false)]
  [InlineData("false", true)]
  public void Keep_no_live_metrics_connection_unless_the_setting_is_false(string? written, bool live)
  {
    // As in Program: the store joins the configuration after the telemetry is registered.
    var configuration = new ConfigurationManager
    {
      [Hoss.Web.Telemetry.ConnectionStringKey] = "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=https://127.0.0.1:9/",
    };
    var services = new ServiceCollection().AddLogging().AddHossTelemetry(configuration);
    configuration[QuietServer.Key] = written;
    using var provider = services.BuildServiceProvider();

    provider.GetRequiredService<IOptions<AzureMonitorOptions>>().Value.EnableLiveMetrics
      .Should().Be(live, "it asks Azure every 5 s whether someone is watching");
  }

  private static IConfiguration Settings(string? written) =>
    new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { [QuietServer.Key] = written }).Build();

  private sealed class Lines : ILogger<QuietServer>
  {
    public List<(LogLevel Level, string Text)> Written { get; } = [];
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
      Written.Add((logLevel, formatter(state, exception)));
  }
}
