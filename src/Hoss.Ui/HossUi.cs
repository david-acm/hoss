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
    services.AddHttpClient();
    services.AddScoped(sp =>
    {
      var http = sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(GameSession));
      http.BaseAddress = new Uri(sp.GetRequiredService<NavigationManager>().BaseUri);
      return new GameSession(http, sp.GetRequiredService<TimeProvider>());
    });
    services.AddScoped<GameHubClient>();
    services.AddScoped<GameSettings>();
    services.AddScoped<SeatMemory>();
    services.AddScoped(_ => new ThemeService(HossThemes.All));
    services.TryAddSingleton(TimeProvider.System);   // times the card motion's queue and the session's retry pauses
    return services;
  }
}
