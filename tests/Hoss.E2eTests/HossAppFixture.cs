using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Polecat;
using Testcontainers.MsSql;

namespace Hoss.E2eTests;

/// <summary>
/// The real host on Kestrel (a random port) over a SQL Server 2025 container, plus one headless
/// Chromium. <c>PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH</c> points Playwright at an installed browser
/// (e.g. /usr/bin/microsoft-edge) where its own download is unavailable.
/// </summary>
public sealed class HossAppFixture : IAsyncLifetime
{
  private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest").Build();
  private HostFactory? _factory;
  private IPlaywright? _playwright;

  public string BaseUrl { get; private set; } = "";

  public IBrowser Browser { get; private set; } = null!;

  public async Task InitializeAsync()
  {
    await _sql.StartAsync();

    _factory = new HostFactory(_sql.GetConnectionString());
    _factory.UseKestrel(0);
    _factory.StartServer();
    BaseUrl = _factory.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!
      .Addresses.First().Replace("[::]", "localhost").TrimEnd('/');

    _playwright = await Playwright.CreateAsync();
    var executable = Environment.GetEnvironmentVariable("PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH");
    Browser = await _playwright.Chromium.LaunchAsync(new()
    {
      Headless = true,
      ExecutablePath = string.IsNullOrWhiteSpace(executable) ? null : executable,
    });
  }

  public async Task DisposeAsync()
  {
    if (Browser is not null)
      await Browser.DisposeAsync();
    _playwright?.Dispose();
    if (_factory is not null)
      await _factory.DisposeAsync();
    await _sql.DisposeAsync();
  }

  private sealed class HostFactory(string connectionString) : WebApplicationFactory<Program>
  {
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
      builder.UseEnvironment("Development");
      builder.ConfigureServices(services =>
        services.ConfigurePolecat(opts => opts.Connection(connectionString)));   // last Connection() wins
    }
  }
}

[CollectionDefinition(nameof(E2eCollection))]
public sealed class E2eCollection : ICollectionFixture<HossAppFixture>;
