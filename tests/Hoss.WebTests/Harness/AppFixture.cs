using Alba;
using Hoss.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Polecat;
using Testcontainers.MsSql;
using Wolverine;

namespace Hoss.WebTests.Harness;

/// <summary>One SQL Server container and one Alba host per test collection.</summary>
public sealed class AppFixture : IAsyncLifetime
{
  // Polecat uses the native json column type, which needs SQL Server 2025.
  private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest").Build();

  public IAlbaHost Host { get; private set; } = null!;

  /// <summary>What the realtime handler pushed, in place of the real hub context.</summary>
  public RecordingHubContext Hub { get; } = new();

  public async Task InitializeAsync()
  {
    await _sql.StartAsync();
    var connectionString = _sql.GetConnectionString();

    Host = await AlbaHost.For<Program>(builder => builder.ConfigureServices(services =>
    {
      services.ConfigurePolecat(opts => opts.Connection(connectionString));   // last Connection() wins
      services.DisableAllExternalWolverineTransports();
      services.AddSingleton<IHubContext<GameHub>>(Hub);                       // last registration wins
    }));
  }

  public Task ResetAsync()
  {
    Hub.Clear();
    return Host.Services.GetRequiredService<IDocumentStore>().Advanced.ResetAllData();
  }

  public async Task DisposeAsync()
  {
    await Host.DisposeAsync();
    await _sql.DisposeAsync();
  }
}

[CollectionDefinition(nameof(IntegrationCollection))]
public sealed class IntegrationCollection : ICollectionFixture<AppFixture>;
