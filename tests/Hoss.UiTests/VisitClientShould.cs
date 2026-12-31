using Hoss.Features.SubmitFeedback;
using Hoss.Features.Usage;
using Hoss.Ui;
using Hoss.UiTests.Harness;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests;

/// <summary>
/// The one client a visit's calls all go through: the visit's random id from the first call, the device's once it is
/// known, whichever class makes the call; the seat's token stays on the game's own calls. Nothing about the player goes into the ids.
/// </summary>
public sealed class VisitClientShould
{
  private static readonly Guid Device = new("5e1f0a2b-0000-4000-8000-00000000d1ce");

  private readonly FakeApi _api = new();

  private VisitClient NewClient() => new(new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });

  [Fact]
  public async Task Send_the_same_random_visit_id_with_every_call()
  {
    var client = NewClient();

    using var first = await client.Http.GetAsync("api/features");
    using var second = await client.Http.GetAsync("api/app-version");

    client.VisitId.Should().NotBe(Guid.Empty);
    _api.Visits.Should().Equal(client.VisitId.ToString(), client.VisitId.ToString());
  }

  [Fact]
  public void Make_a_new_id_for_each_visit() =>
    NewClient().VisitId.Should().NotBe(NewClient().VisitId);

  [Fact]
  public async Task Send_the_device_id_only_once_it_is_known()
  {
    var client = NewClient();
    using var before = await client.Http.GetAsync("api/features");

    client.UseDevice(Device);
    using var after = await client.Http.GetAsync("api/features");

    _api.Devices.Select(d => d.Device).Should().Equal(null, Device.ToString());
  }

  /// <summary>As the hosts put the UI together (<c>AddHossUi</c>): a class with a client of its own would send none of this.</summary>
  [Fact]
  public async Task Carry_the_visit_and_the_device_on_the_sessions_calls_and_the_usage_reports_alike()
  {
    await using var services = Ui();
    await using var page = services.CreateAsyncScope();
    var session = page.ServiceProvider.GetRequiredService<GameSession>();
    var usage = page.ServiceProvider.GetRequiredService<VisitUsage>();
    var client = page.ServiceProvider.GetRequiredService<VisitClient>();
    client.UseDevice(Device);

    await session.LoadAsync(123456, playerId: 1, token: "the-seats-token");
    await usage.SendUsageAsync(UsageEvent.JoinByCode);

    _api.Requests.Select(r => r.Method).Should().Equal(HttpMethod.Get, HttpMethod.Post);
    _api.Visits.Should().Equal(client.VisitId.ToString(), client.VisitId.ToString());
    _api.Devices.Select(d => d.Device).Should().Equal(Device.ToString(), Device.ToString());
  }

  /// <summary>Only the game's calls need the seat's token, so nothing else this visit sends while seated carries it.</summary>
  [Fact]
  public async Task Keep_the_seats_token_on_the_games_calls_only()
  {
    await using var services = Ui();
    await using var page = services.CreateAsyncScope();
    var session = page.ServiceProvider.GetRequiredService<GameSession>();
    var settings = page.ServiceProvider.GetRequiredService<ServerSettingsClient>();
    await session.LoadAsync(123456, playerId: 1, token: "the-seats-token");

    await page.ServiceProvider.GetRequiredService<VisitUsage>().SendUsageAsync(UsageEvent.TipSheetOpened);
    await page.ServiceProvider.GetRequiredService<FeedbackClient>().SendFeedbackAsync(new SubmitFeedback("Hi"));
    await page.ServiceProvider.GetRequiredService<FeedbackClient>().ReadFeedbackInboxAsync("the-inbox-key", page: 1, category: null);
    await settings.ReadFeaturesAsync();
    await settings.ReadAppVersionAsync();
    await session.ReadyAsync();

    _api.SeatTokens.Select(s => (s.PathAndQuery, s.Token)).Should().Equal(
      ("/api/games/123456?playerId=1", "the-seats-token"),
      ("/api/usage", null),
      ("/api/feedback", null),
      ("/api/feedback?page=1", null),
      ("/api/features", null),
      ("/api/app-version", null),
      ("/api/games/123456/players/1/ready", "the-seats-token"),
      ("/api/games/123456?playerId=1", "the-seats-token"));
  }

  [Fact]
  public async Task Give_each_page_a_visit_of_its_own()
  {
    await using var services = Ui();
    await using var one = services.CreateAsyncScope();
    await using var other = services.CreateAsyncScope();

    one.ServiceProvider.GetRequiredService<VisitClient>().VisitId
      .Should().NotBe(other.ServiceProvider.GetRequiredService<VisitClient>().VisitId);
  }

  /// <summary>A report still on its way as the player leaves is not cut off: the page's services go, the client doesn't.</summary>
  [Fact]
  public async Task Let_a_report_go_out_as_the_page_closes()
  {
    await using var services = Ui();
    VisitUsage usage;
    await using (var page = services.CreateAsyncScope())
      usage = page.ServiceProvider.GetRequiredService<VisitUsage>();

    await usage.SendUsageAsync(UsageEvent.LearnSkipped);

    _api.Usage.Should().Equal(("LearnSkipped", null));
  }

  private ServiceProvider Ui() => new ServiceCollection()
    .AddSingleton<HttpMessageHandler>(_api)
    .AddScoped<NavigationManager>(_ => new Navigation())
    .AddLogging()
    .AddHossUi(new Uri("https://api.example/"))
    .BuildServiceProvider();

  private sealed class Navigation : NavigationManager
  {
    public Navigation() => Initialize("https://hoss.example/", "https://hoss.example/");
  }
}
