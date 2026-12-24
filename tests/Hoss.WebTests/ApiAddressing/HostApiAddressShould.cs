using System.Collections.Concurrent;
using Hoss.Features.RateLimits;
using Hoss.Ui;
using Hoss.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hoss.WebTests.ApiAddressing;

/// <summary>
/// The web host's pages call the API, the hub and the connection check at the host's own address (issue 477): the
/// <c>Api:Address</c> setting, or the address the server listens on. The page's address in the browser is another one
/// here, so a call resolved against it would never arrive. A small host on a real port, no database.
/// </summary>
public sealed class HostApiAddressShould
{
  /// <summary>The page's address in the browser; nothing answers there.</summary>
  private const string Page = "http://page.invalid/";

  [Fact]
  public async Task Call_the_api_at_the_address_the_server_listens_on()
  {
    await using var host = await PagesHost.StartAsync();

    await host.Page<GameSession>().CreateGameAsync();

    host.Calls.Should().Equal(new Call("/api/games", Relayed: true));
  }

  [Fact]
  public async Task Connect_the_hub_at_the_address_the_server_listens_on()
  {
    await using var host = await PagesHost.StartAsync();

    await host.Page<GameHubClient>().ConnectAsync(42);

    host.Calls.Should().Equal(new Call("/hubs/game/negotiate", Relayed: true));
  }

  [Fact]
  public async Task Check_the_connection_at_the_address_the_server_listens_on()
  {
    await using var host = await PagesHost.StartAsync();
    var status = host.Page<ConnectionStatus>();

    await status.CheckAsync();

    status.Notice.Should().Be(ConnectionNotice.None);
    host.Calls.Should().Equal(new Call("/health/live", Relayed: false));
  }

  [Theory]
  [InlineData("http://*:0")]   // every address of the machine, as in the container: http://[::]:8080
  [InlineData("http://localhost:0")]
  [InlineData("http://127.0.0.1:0")]
  public async Task Reach_the_server_however_it_listens(string url)
  {
    if (url.Contains("localhost", StringComparison.Ordinal))
      url = url.Replace(":0", $":{FreePort()}", StringComparison.Ordinal);   // Kestrel takes no port 0 on localhost
    await using var host = await PagesHost.StartAsync(url);

    await host.Page<GameSession>().CreateGameAsync();

    host.Calls.Should().ContainSingle();
  }

  [Fact]
  public async Task Call_the_api_at_the_configured_address()
  {
    await using var api = await PagesHost.StartAsync();
    await using var pages = await PagesHost.StartAsync(apiAddress: api.Address);

    await pages.Page<GameSession>().CreateGameAsync();
    await pages.Page<ConnectionStatus>().CheckAsync();

    api.Calls.Select(c => c.Path).Should().Equal("/api/games", "/health/live");
    pages.Calls.Should().BeEmpty();
  }

  [Fact]
  public async Task Keep_the_players_links_at_the_pages_own_address()
  {
    await using var host = await PagesHost.StartAsync();

    var invite = host.Page<ExternalLinks>().Resolve("/games/123456", host.Page<NavigationManager>());

    invite.Should().Be(new Uri("http://page.invalid/games/123456"));
  }

  private static int FreePort()
  {
    using var probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
    probe.Start();
    return ((System.Net.IPEndPoint)probe.LocalEndpoint).Port;
  }

  private sealed record Call(string Path, bool Relayed);

  /// <summary>A host with the pages' services as Program registers them; it answers every call 503 and records it.</summary>
  private sealed class PagesHost(WebApplication app, ConcurrentQueue<Call> calls) : IAsyncDisposable
  {
    private readonly AsyncServiceScope _page = app.Services.CreateAsyncScope();

    public ConcurrentQueue<Call> Calls => calls;

    public string Address => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

    public T Page<T>() where T : notnull => _page.ServiceProvider.GetRequiredService<T>();

    public static async Task<PagesHost> StartAsync(string url = "http://127.0.0.1:0", string? apiAddress = null)
    {
      var key = RelayKey.New();
      var calls = new ConcurrentQueue<Call>();
      var builder = WebApplication.CreateBuilder();
      builder.Logging.ClearProviders();
      builder.WebHost.UseUrls(url);
      builder.Configuration[HostApiAddress.Setting] = apiAddress;
      builder.Services.AddSingleton(key);
      builder.Services.AddHossApiAddress();
      builder.Services.AddHossUi();
      builder.Services.AddScoped<NavigationManager>(_ => new PageAddress());
      var app = builder.Build();
      app.Run(context =>
      {
        calls.Enqueue(new Call(context.Request.Path, key.Proves(context.Request.Headers[RelayKey.Header])));
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        return Task.CompletedTask;
      });
      await app.StartAsync();
      return new PagesHost(app, calls);
    }

    public async ValueTask DisposeAsync()
    {
      await _page.DisposeAsync();
      await app.DisposeAsync();
    }
  }

  private sealed class PageAddress : NavigationManager
  {
    public PageAddress() => Initialize(HostApiAddressShould.Page, HostApiAddressShould.Page);
  }
}
