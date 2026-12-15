using Wolverine.Http;

namespace Hoss.Features.GetFeatures;

public static class GetFeaturesEndpoint
{
  /// <summary>
  /// The feature flags for the iOS app (docs/feature-flags.md): <c>{ name: bool }</c> for every name of
  /// <see cref="HossFeatures"/>, as the host keeps them (App Configuration, or the defaults). No game, no seat token, no
  /// other configuration: nothing here is secret.
  /// </summary>
  [WolverineGet(HossFeatures.Route)]
  public static Dictionary<string, bool> Get(FeatureFlags flags) => new(flags.All);
}
