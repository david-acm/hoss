using Hoss.Ui;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hoss.UiTests;

/// <summary>
/// Where the UI finds the API and the hub (docs/decisions/0008-shared-contracts.md): always the host's own setting, whatever
/// address the page is at. A host that isn't the API server (the iOS app, whose pages come from <c>app://</c>) passes the
/// server's; the web host registers its own (<c>HostApiAddressShould</c>).
/// </summary>
public class ApiAddressShould
{
  private const string Page = "https://hoss.example/";

  [Fact]
  public async Task Call_the_api_at_the_address_the_web_host_registers()
  {
    var api = new Recording();
    await using var services = Ui(api, services => services.AddSingleton(new ApiAddress(new Uri("https://api.example/"))).AddHossUi());

    await services.CreateScope().ServiceProvider.GetRequiredService<GameSession>().CreateGameAsync();

    api.Requests.Should().Equal(new Uri("https://api.example/api/games"));
  }

  [Theory]
  [InlineData(null, "https://hoss.example/games/123456")]   // the web: the page's own origin
  [InlineData("https://api.example/", "https://api.example/games/123456")]   // the app: the site's address
  public async Task Give_players_links_at_the_sites_address(string? passed, string link)
  {
    await using var services = Ui(new Recording(), services => services.AddHossUi(passed is null ? null : new Uri(passed)));

    services.GetRequiredService<ExternalLinks>().Resolve("/games/123456", new Navigation(Page)).Should().Be(new Uri(link));
  }

  [Fact]
  public async Task Call_the_api_at_the_configured_address()
  {
    var api = new Recording();
    await using var services = Ui(api, services => services.AddHossUi(new Uri("https://api.example/")));

    await services.CreateScope().ServiceProvider.GetRequiredService<GameSession>().CreateGameAsync();

    api.Requests.Should().Equal(new Uri("https://api.example/api/games"));
  }

  [Fact]
  public async Task Connect_the_hub_at_the_configured_address()
  {
    await using var hub = new Hub(new ApiAddress(new Uri("https://api.example/")));

    await hub.ConnectAsync(42);

    hub.Url.Should().Be(new Uri("https://api.example/hubs/game"));
  }

  [Theory]
  [InlineData("https://api.example", "https://api.example/api/games")]
  [InlineData("https://api.example/hoss", "https://api.example/hoss/api/games")]
  [InlineData("https://api.example/hoss/", "https://api.example/hoss/api/games")]
  public void Resolve_calls_under_the_configured_path(string configured, string call) =>
    new Uri(new ApiAddress(new Uri(configured)).Base, "api/games").Should().Be(new Uri(call));

  [Fact]
  public void Refuse_a_relative_address() =>
    FluentActions.Invoking(() => new ApiAddress(new Uri("api", UriKind.Relative))).Should().Throw<ArgumentException>();

  private static ServiceProvider Ui(Recording api, Action<IServiceCollection> addUi)
  {
    var services = new ServiceCollection();
    services.AddSingleton<HttpMessageHandler>(api);
    services.AddScoped<NavigationManager>(_ => new Navigation(Page));
    services.AddLogging();
    addUi(services);
    return services.BuildServiceProvider();
  }

  /// <summary>The API: records each request's full address, answers nothing useful.</summary>
  private sealed class Recording : HttpMessageHandler
  {
    public List<Uri> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
      Requests.Add(request.RequestUri!);
      return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable));
    }
  }

  /// <summary>The real hub client, its URL recorded and its transport refused at once (no socket opens).</summary>
  private sealed class Hub(ApiAddress api) : GameHubClient(api, NullLogger<GameHubClient>.Instance)
  {
    public Uri? Url { get; private set; }

    protected override void ConfigureConnection(HttpConnectionOptions options)
    {
      Url = options.Url;
      options.HttpMessageHandlerFactory = _ => new Refused();
    }
  }

  private sealed class Refused : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
      throw new HttpRequestException("refused");
  }

  private sealed class Navigation : NavigationManager
  {
    public Navigation(string baseUri) => Initialize(baseUri, baseUri);
  }
}
