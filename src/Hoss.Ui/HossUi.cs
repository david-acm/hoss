using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Hoss.Features.GetFeatures;
using Hoss.Features.RateLimits;
using Hoss.Ui.Theme;
using MudBlazor.Services;

namespace Hoss.Ui;

public static class HossUi
{
  /// <summary>
  /// MudBlazor plus the per-circuit services (session, hub client, theme). The API and the hub are at the host's
  /// <see cref="ApiAddress"/>: a host that isn't the API server (the iOS app) passes the server's address as
  /// <paramref name="apiAddress"/>, which its links use too; the web host, which serves both, passes none and registers its
  /// own (<c>AddHossApiAddress</c>), its links staying at the page's address. A host with no browser tabs passes
  /// <paramref name="openLink"/> to open pages outside the game (<see cref="ExternalLinks"/>). A host whose web view has no
  /// share sheet (navigator.share) passes <paramref name="share"/> for the lobby's INVITE (<see cref="Sharing"/>), and one
  /// whose web view can't vibrate passes <paramref name="haptic"/> to play the table's vibration patterns natively
  /// (<see cref="Haptics"/>). A host that is not the server passes <paramref name="featuresFromApi"/> to read the feature
  /// flags from <c>GET /api/features</c> (<see cref="FeatureFetch"/>); on the web the server keeps them itself. A host whose
  /// web view lets the page read the device's tilt without a prompt passes <paramref name="motion"/>, which asks for the
  /// page (<see cref="MotionAccess"/>: the season's snow follows the tilt with no tap). A host that can show the system's
  /// own rating prompt (the iOS app) passes <paramref name="review"/>, which asks for it when <see cref="ReviewAsk"/>
  /// decides (issue 303); the web passes nothing, so the UI never asks there. A host with a switch of its own for the
  /// device's screen passes <paramref name="keepScreenOn"/> (<see cref="ScreenLock"/>); the web asks the browser.
  /// </summary>
  public static IServiceCollection AddHossUi(this IServiceCollection services, Uri? apiAddress = null, Func<Uri, Task>? openLink = null,
    Func<Uri, string, Task>? share = null, Func<string, Task>? haptic = null, bool featuresFromApi = false,
    Func<Task>? motion = null, Func<Task<IReadOnlyList<TipOffer>>>? loadTips = null,
    Func<TipSize, Task<TipResult>>? tip = null, Uri? tipsWebLink = null, Uri? appStoreUrl = null, Func<Task>? review = null,
    string? appVersion = null, Action<bool>? keepScreenOn = null)
  {
    services.AddMudServices();
    if (apiAddress is not null)
      services.AddSingleton(new ApiAddress(apiAddress));
    services.AddSingleton(new ExternalLinks(apiAddress, openLink));
    services.AddSingleton(new Sharing(share));
    services.AddSingleton(new Haptics(haptic));
    services.AddSingleton(new MotionAccess(motion));
    services.AddSingleton(new ScreenLock(keepScreenOn));
    services.AddSingleton(new Tips(loadTips, tip, tipsWebLink));
    services.AddSingleton(new AppStoreListing(openLink is null ? appStoreUrl : null));
    services.TryAddSingleton(new FeatureFlags());   // the web host registers its own first and keeps it up to date
    services.AddSingleton(new FeatureFetch(featuresFromApi));
    services.AddSingleton(new AppVersionCheck(appVersion));
    // One connection pool for every session of the process, as IHttpClientFactory gave the web host; that package needs
    // the ASP.NET Core shared framework, which an iOS app doesn't have. HttpClientHandler is each platform's own stack.
    services.TryAddSingleton<HttpMessageHandler>(_ => new HttpClientHandler());
    services.AddScoped(sp => new VisitClient(Http(sp)));   // one for all of a visit's calls: it carries the visit, device and seat headers
    services.AddScoped<VisitUsage>();
    services.AddScoped<FeedbackClient>();
    services.AddScoped<ServerSettingsClient>();
    services.AddScoped(sp => new GameSession(sp.GetRequiredService<VisitClient>(), sp.GetRequiredService<TimeProvider>()));
    // The upfront connection status for issue 332: its own client on the same connection pool, checking the server's liveness.
    services.AddScoped(sp => new ConnectionStatus(
      sp.GetRequiredService<HttpMessageHandler>(),
      sp.GetRequiredService<ApiAddress>(),
      sp.GetRequiredService<TimeProvider>()));
    services.AddScoped<GameHubClient>();
    services.AddScoped<GameSettings>();
    services.AddScoped<SeatMemory>();
    services.AddScoped<BotLevelMemory>();
    services.AddScoped<LessonMemory>();
    services.AddScoped<PlayerMemory>();
    services.AddScoped<JustStarted>();
    services.AddScoped<FirstVisit>();
    services.AddScoped<NewTable>();
    services.AddScoped<SettingsMemory>();
    services.AddScoped<WhatsNewMemory>();
    services.AddScoped<ReactionHintMemory>();
    services.AddScoped<SupporterMemory>();
    services.AddScoped<TipPromptMemory>();
    services.AddScoped<Records.RecordMemory>();
    services.AddSingleton(new ReviewHook(review));
    services.AddScoped(sp => new ReviewAsk(sp.GetRequiredService<ReviewHook>(), sp.GetRequiredService<Microsoft.JSInterop.IJSRuntime>(),
      sp.GetRequiredService<TimeProvider>(), sp.GetRequiredService<FeatureFlags>(), sp.GetRequiredService<VisitUsage>()));
    services.AddScoped<FeatureMemory>();
    services.AddScoped<AppVersionMemory>();
    services.TryAddSingleton(_ => WhatsNew.ReleaseNotes.Embedded());   // What's new: the notes built into Hoss.Ui
    services.AddScoped(_ => new ThemeService(HossThemes.All));
    services.AddScoped<Text.UiLanguage>();   // the page's language (Layout/LanguageProvider)
    services.TryAddSingleton(sp => new SeasonCalendar(sp.GetRequiredService<TimeProvider>()));   // Christmas from Dec 1 to Jan 6
    services.TryAddSingleton(sp => new Greeter(sp.GetRequiredService<TimeProvider>()));   // the landing page's hello to a remembered name
    services.TryAddSingleton<SeasonIcons>();   // the app icon for the season: the page's icon links, the iOS app's icon
    services.TryAddSingleton(TimeProvider.System);   // times the card motion's queue and the session's retry pauses
    return services;
  }

  /// <summary>
  /// A visit's client: the shared handler, the API's address, and the web host's relay key when it has one (the web
  /// host's sessions call the API from the host itself, so the rate limits count them overall only; ADR 0012).
  /// </summary>
  private static HttpClient Http(IServiceProvider sp)
  {
    var http = new HttpClient(new WaitingCalls(sp.GetRequiredService<ConnectionStatus>(), sp.GetRequiredService<FeatureFlags>(), sp.GetRequiredService<HttpMessageHandler>()), disposeHandler: false)
    {
      BaseAddress = sp.GetRequiredService<ApiAddress>().Base,
    };
    if (sp.GetService<RelayKey>() is { } relay)
      http.DefaultRequestHeaders.Add(RelayKey.Header, relay.Value);
    return http;
  }
}
