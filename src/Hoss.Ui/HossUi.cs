using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Hoss.Ui.Theme;
using MudBlazor.Services;

namespace Hoss.Ui;

public static class HossUi
{
  /// <summary>
  /// MudBlazor plus the per-circuit services (session, hub client, theme). The API is called over HTTP at the page's own base
  /// address, so the same components work from a host that isn't the API server (a MAUI shell).
  /// </summary>
  public static IServiceCollection AddHossUi(this IServiceCollection services)
  {
    services.AddMudServices();
    // One connection pool for every session of the process, as IHttpClientFactory gave the web host; that package needs
    // the ASP.NET Core shared framework, which an iOS app doesn't have. HttpClientHandler is each platform's own stack.
    services.TryAddSingleton<HttpMessageHandler>(_ => new HttpClientHandler());
    services.AddScoped(sp => new GameSession(
      new HttpClient(sp.GetRequiredService<HttpMessageHandler>(), disposeHandler: false)
      {
        BaseAddress = new Uri(sp.GetRequiredService<NavigationManager>().BaseUri),
      },
      sp.GetRequiredService<TimeProvider>()));
    services.AddScoped<GameHubClient>();
    services.AddScoped<GameSettings>();
    services.AddScoped<SeatMemory>();
    services.AddScoped(_ => new ThemeService(HossThemes.All));
    services.TryAddSingleton(TimeProvider.System);   // times the card motion's queue and the session's retry pauses
    return services;
  }

  public static IServiceCollection AddHossUi(this IServiceCollection services, Uri? apiAddress, Func<Uri, Task>? openLink = null) =>
    throw new NotImplementedException();
}
