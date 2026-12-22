using Microsoft.Extensions.Configuration;
using Wolverine.Http;

namespace Hoss.Features.GetAppVersion;

public static class GetAppVersionEndpoint
{
  /// <summary>
  /// The server-controlled minimum iOS app versions (issue #363): read from <c>Hoss:IosVersion:Recommended</c> and
  /// <c>Hoss:IosVersion:Mandatory</c> (Azure App Configuration or host configuration), each ignored when it is above the
  /// newest version released in the App Store (<see cref="AppVersionCeiling"/>, issue #414).
  /// </summary>
  [WolverineGet(AppVersionPolicy.Route)]
  public static AppVersionPolicy Get(IConfiguration configuration, AppVersionCeiling ceiling) =>
    ceiling.Apply(new(Normalize(configuration[AppVersionPolicy.RecommendedKey]),
                      Normalize(configuration[AppVersionPolicy.MandatoryKey])));

  private static string? Normalize(string? value) =>
    string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
