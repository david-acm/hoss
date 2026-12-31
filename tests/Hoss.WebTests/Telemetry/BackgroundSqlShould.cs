using System.Collections.Concurrent;
using System.Diagnostics;
using Hoss.Web;
using Hoss.WebTests.AppApi;
using Hoss.WebTests.Harness;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Trace;
using Polecat;
using Wolverine;
using Wolverine.Runtime;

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

  /// <summary>
  /// A host nobody plays on, signed in to its database with the rights production's app has and no more: Wolverine's
  /// work on its stored messages (the count, the scheduled-message poll) makes no failed call, because every failed one is
  /// sent, around the clock. The count did, every 5 s (about 17,000 a day): it asks <c>sys.dm_db_partition_stats</c> first,
  /// which those rights don't allow. Both run faster here, so that they have run many times when it looks. The host runs in
  /// Wolverine's single-server mode, to start that work at once; production runs the default mode, whose calls between
  /// servers (heartbeats, who runs what) this does not check.
  /// </summary>
  [Fact]
  public async Task Send_no_failed_call_of_an_idle_host_with_productions_database_rights()
  {
    const string database = "production_rights";
    var connectionString = await WithProductionRightsAsync(database);
    await using var host = await AlbaHost.For<Program>(builder => builder
      .UseSetting("FeatureManagement:RateLimits", "false")
      .ConfigureServices(services =>
      {
        services.ConfigurePolecat(opts => opts.Connection(connectionString));   // last Connection() wins
        services.DisableAllExternalWolverineTransports();
        services.RunWolverineInSoloMode();                                      // its background work starts with the host
        services.ConfigureWolverine(opts =>
        {
          opts.Durability.UpdateMetricsPeriod = TimeSpan.FromMilliseconds(100);
          opts.Durability.ScheduledJobFirstExecution = TimeSpan.Zero;
          opts.Durability.ScheduledJobPollingTime = TimeSpan.FromMilliseconds(250);
        });
      }));
    var agents = host.Services.GetRequiredService<IWolverineRuntime>().Agents;
    (await Eventually(() => agents.AllRunningAgentUris().Any(uri => uri.Scheme == "wolverinedb")))
      .Should().BeTrue("Wolverine's work on the stored messages runs on this host");

    var ended = new Ended();
    using var provider = Provider(ended);
    IEnumerable<Activity> Calls() => ended.Spans.Where(a => a.Kind == ActivityKind.Client && a.TagObjects.Any(t => database.Equals(t.Value)));

    (await Eventually(() => Calls().Count() >= 30)).Should().BeTrue("the host polls its database while nobody plays");
    Calls().Where(a => a.Recorded && a.Status == ActivityStatusCode.Error)
      .Select(a => a.StatusDescription).Distinct()
      .Should().BeEmpty("a call that always fails hides the one that matters");
  }

  /// <summary>
  /// An empty database whose user holds what <c>infra/sql/grant-app-identity.sql</c> grants production's app, read from that
  /// script; the connection string that signs in as that user.
  /// </summary>
  private async Task<string> WithProductionRightsAsync(string database)
  {
    var server = new SqlConnectionStringBuilder(fixture.ConnectionString);
    var script = await File.ReadAllLinesAsync(Path.Join(Contracts.Source("infra/sql"), "grant-app-identity.sql"));
    var grants = script.Where(line => line.StartsWith("ALTER ROLE", StringComparison.Ordinal) || line.StartsWith("GRANT", StringComparison.Ordinal)).ToList();
    grants.Should().NotBeEmpty("the script grants the app its rights line by line");

    await ExecuteAsync(server.ConnectionString, $"CREATE DATABASE {database}");
    await ExecuteAsync(server.ConnectionString, $"CREATE LOGIN {database} WITH PASSWORD = N'{server.Password}'");
    server.InitialCatalog = database;
    await ExecuteAsync(server.ConnectionString, $"CREATE USER {database} FOR LOGIN {database}");
    await ExecuteAsync(server.ConnectionString, string.Join('\n', grants).Replace("$(IdentityName)", database, StringComparison.Ordinal));

    server.UserID = database;
    return server.ConnectionString;
  }

  private static async Task ExecuteAsync(string connectionString, string sql)
  {
    await using var connection = new SqlConnection(connectionString);
    await connection.OpenAsync();
    await using var command = new SqlCommand(sql, connection);
    await command.ExecuteNonQueryAsync();
  }

  /// <summary>Polls (never sleeps a fixed time) until <paramref name="condition"/> holds, for up to 30 s.</summary>
  private static async Task<bool> Eventually(Func<bool> condition)
  {
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
    while (!condition())
    {
      if (timeout.IsCancellationRequested)
        return false;
      await Task.Delay(TimeSpan.FromMilliseconds(20), CancellationToken.None);
    }
    return true;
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
