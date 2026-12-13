using Hoss.Ui;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hoss.UiTests;

/// <summary>
/// Where the UI finds the API and the hub (docs/decisions/0008-shared-contracts.md). The web host serves the pages, the
/// API and the hub together, so by default they are the page's own origin; a host that isn't the API server (the iOS
/// app, whose pages come from <c>app://</c>) configures the server's address.
/// </summary>
public class ApiAddressShould
{
  private const string Page = "https://hoss.example/";

  [Fact]
  public async Task Call_the_api_at_the_pages_own_origin()
  {
    var api = new Recording();
    await using var services = Ui(api, services => services.AddHossUi());

    await services.CreateScope().ServiceProvider.GetRequiredService<GameSession>().CreateGameAsync();

    api.Requests.Should().Equal(new Uri("https://hoss.example/api/games"));
  }

  [Fact]
  public async Task Connect_the_hub_at_the_pages_own_origin()
  {
    await using var hub = new Hub(new Navigation(Page));

    await hub.ConnectAsync(42);

    hub.Url.Should().Be(new Uri("https://hoss.example/hubs/game"));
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
    await using var hub = new Hub(new Navigation("app://0.0.0.1/"), new ApiAddress(new Uri("https://api.example/")));

    await hub.ConnectAsync(42);

    hub.Url.Should().Be(new Uri("https://api.example/hubs/game"));
  }

  [Theory]
  [InlineData("https://api.example", "https://api.example/api/games")]
  [InlineData("https://api.example/hoss", "https://api.example/hoss/api/games")]
  [InlineData("https://api.example/hoss/", "https://api.example/hoss/api/games")]
  public void Resolve_calls_under_the_configured_path(string configured, string call) =>
    new Uri(new ApiAddress(new Uri(configured)).For(new Navigation(Page)), "api/games").Should().Be(new Uri(call));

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
  private sealed class Hub(NavigationManager navigation, ApiAddress? api = null) : GameHubClient(navigation, NullLogger<GameHubClient>.Instance, api)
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
