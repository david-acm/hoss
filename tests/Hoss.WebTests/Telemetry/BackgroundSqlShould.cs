using System.Collections.Concurrent;
using System.Diagnostics;
using Hoss.Web;
using Hoss.WebTests.Harness;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace Hoss.WebTests.Telemetry;

/// <summary>
/// Which SQL calls are sent to Application Insights (docs/telemetry.md#cost): the ones a request, a push or a bot's turn
/// made, and every failed or slow one; not the background polling, which was most of the daily cap. Run through the real
/// registration and real SQL calls, so a distro upgrade that renames a span's tags shows here.
/// </summary>
[Collection(nameof(IntegrationCollection))]
public class BackgroundSqlShould(AppFixture fixture)
{
  private const string TestSource = "Hoss.Tests.BackgroundSql";

  [Fact]
  public async Task Leave_out_a_quick_call_nothing_asked_for() =>
    (await SentAsync("SELECT 1")).Should().BeFalse();

  [Fact]
  public async Task Keep_a_call_made_for_a_request() =>
    (await SentAsync("SELECT 1", parent: "POST /api/games")).Should().BeTrue();

  [Fact]
  public async Task Leave_out_a_quick_call_of_wolverines_node_check() =>
    (await SentAsync("SELECT 1", parent: "wolverine_node_assignments")).Should().BeFalse();

  [Fact]
  public async Task Keep_a_background_call_that_failed() =>
    (await SentAsync("SELECT 1 / 0")).Should().BeTrue();

  [Fact]
  public async Task Keep_a_slow_background_call() =>
    (await SentAsync("WAITFOR DELAY '00:00:00.400'")).Should().BeTrue();

  [Theory]
  [InlineData("wolverine_node_assignments", false)]
  [InlineData("Hoss.Features.Bots.BotTurn", true)]
  public void Leave_out_the_node_check_itself_but_no_other_span(string name, bool sent)
  {
    var ended = new Ended();
    using var provider = Provider(ended);
    using var source = new ActivitySource(TestSource);

    source.StartActivity(name)!.Dispose();

    ended.Spans.Should().ContainSingle(a => a.Source.Name == TestSource).Which.Recorded.Should().Be(sent);
  }

  /// <summary>Runs <paramref name="sql"/> and says whether its span is still marked for export after Hoss's processors.</summary>
  private async Task<bool> SentAsync(string sql, string? parent = null)
  {
    var ended = new Ended();
    using var provider = Provider(ended);
    using var source = new ActivitySource(TestSource);
    // tempdb tells this call's span from the host's own polling, which the same process-wide listener sees.
    var database = new SqlConnectionStringBuilder(fixture.ConnectionString)
    {
      InitialCatalog = "tempdb",
    };
    Activity.Current = null;   // a background call has no parent; the change ends with this async method
    await using var connection = new SqlConnection(database.ConnectionString);
    await connection.OpenAsync();
    using (parent is null ? null : source.StartActivity(parent))
    {
      await using var command = new SqlCommand(sql, connection);
      try
      {
        await command.ExecuteScalarAsync();
      }
      catch (SqlException e) when (e.Number == 8134)
      {
        // divide by zero: the failed call under test
      }
    }

    return ended.Spans.Should().ContainSingle(a => a.Kind == ActivityKind.Client && a.TagObjects.Any(t => "tempdb".Equals(t.Value)))
      .Which.Recorded;
  }

  /// <summary>The app's own registration, every trace sampled, and a processor that runs after Hoss's.</summary>
  private static TracerProvider Provider(Ended ended)
  {
    var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
      [Hoss.Web.Telemetry.ConnectionStringKey] = "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=https://127.0.0.1:9/",
    }).Build();
    var services = new ServiceCollection().AddLogging().AddHossTelemetry(configuration);
    services.ConfigureOpenTelemetryTracerProvider(tracing =>
      tracing.AddSource(TestSource).SetSampler(new AlwaysOnSampler()).AddProcessor(ended));
    return services.BuildServiceProvider().GetRequiredService<TracerProvider>();
  }

  private sealed class Ended : BaseProcessor<Activity>
  {
    public ConcurrentBag<Activity> Spans { get; } = [];

    public override void OnEnd(Activity data) => Spans.Add(data);
  }
}
