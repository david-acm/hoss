using Hoss.Features.RateLimits;
using Hoss.Ui;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests;

/// <summary>
/// The web pages' own API calls carry the web host's relay key (docs/decisions/0012-rate-limits.md), so the server can
/// tell them from a client's and skip the per-client limits. A host with no key (the iOS app) sends none.
/// </summary>
public class RelayHeaderShould
{
  [Fact]
  public async Task Send_the_hosts_relay_key_with_every_call()
  {
    var key = new RelayKey("the-hosts-key");
    var api = new Recording();
    await using var services = Ui(api, services => services.AddSingleton(key).AddSingleton(new ApiAddress(new Uri("https://api.example/"))).AddHossUi());

    await services.CreateScope().ServiceProvider.GetRequiredService<GameSession>().CreateGameAsync();

    api.Relayed.Should().NotBeEmpty().And.OnlyContain(sent => sent == "the-hosts-key");
  }

  [Fact]
  public async Task Send_the_hosts_relay_key_on_the_live_connection()
  {
    await using var services = Ui(new Recording(), services => services.AddSingleton(new RelayKey("the-hosts-key")).AddSingleton(new ApiAddress(new Uri("https://api.example/"))).AddHossUi());
    var options = new HttpConnectionOptions();

    services.CreateScope().ServiceProvider.GetRequiredService<GameHubClient>().Prepare(options);

    options.Headers.Should().Contain(RelayKey.Header, "the-hosts-key");
  }

  [Fact]
  public async Task Send_no_relay_key_on_the_live_connection_from_a_host_without_one()
  {
    await using var services = Ui(new Recording(), services => services.AddHossUi(new Uri("https://api.example/")));
    var options = new HttpConnectionOptions();

    services.CreateScope().ServiceProvider.GetRequiredService<GameHubClient>().Prepare(options);

    options.Headers.Should().NotContainKey(RelayKey.Header);
  }

  [Fact]
  public async Task Send_no_relay_key_from_a_host_without_one()
  {
    var api = new Recording();
    await using var services = Ui(api, services => services.AddHossUi(new Uri("https://api.example/")));

    await services.CreateScope().ServiceProvider.GetRequiredService<GameSession>().CreateGameAsync();

    api.Calls.Should().BePositive();
    api.Relayed.Should().BeEmpty();
  }

  private static ServiceProvider Ui(Recording api, Action<IServiceCollection> addUi)
  {
    var services = new ServiceCollection();
    services.AddSingleton<HttpMessageHandler>(api);
    services.AddScoped<NavigationManager>(_ => new Navigation("https://hoss.example/"));
    services.AddLogging();
    addUi(services);
    return services.BuildServiceProvider();
  }

  /// <summary>The API: records each call's relay header, answers nothing useful.</summary>
  private sealed class Recording : HttpMessageHandler
  {
    public int Calls { get; private set; }

    public List<string> Relayed { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
      Calls++;
      if (request.Headers.TryGetValues(RelayKey.Header, out var values))
        Relayed.AddRange(values);
      return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable));
    }
  }

  private sealed class Navigation : NavigationManager
  {
    public Navigation(string baseUri) => Initialize(baseUri, baseUri);
  }
}
