using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;

namespace Hoss.Ui;

public static class HossUi
{
  /// <summary>
  /// MudBlazor plus the two per-circuit services. The API is called over HTTP at the page's own base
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
      return new GameSession(http);
    });
    services.AddScoped<GameHubClient>();
    return services;
  }
}
