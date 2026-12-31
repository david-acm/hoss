using Microsoft.Extensions.Configuration;

namespace Hoss.E2eTests;

/// <summary>
/// The local host's feature flags for one test: the last configuration source, so what it sets wins over
/// appsettings and the environment, and empty (the defaults) otherwise. Switching raises a configuration reload, so
/// Microsoft.FeatureManagement reads the new values and the host's flag refresh never switches them back mid-test
/// (docs/feature-flags.md). The one switchboard of <see cref="HossAppFixture.WithFlags"/>,
/// <see cref="HossAppFixture.WithFlagsAsync"/> and <see cref="HossAppFixture.WithFeature"/>.
/// </summary>
public sealed class E2eFlags : ConfigurationProvider, IConfigurationSource
{
  public IConfigurationProvider Build(IConfigurationBuilder builder) => this;

  /// <summary>The named flags on (the rest as configured elsewhere).</summary>
  public void On(IEnumerable<string> names)
  {
    foreach (var name in names)
      Data[$"FeatureManagement:{name}"] = "true";
    OnReload();
  }

  /// <summary>
  /// The named flags back to what the rest of the configuration says. Their keys go: one left behind, even with no value,
  /// would hide what another source says of the flag.
  /// </summary>
  public void Off(IEnumerable<string> names)
  {
    foreach (var name in names)
      Data.Remove($"FeatureManagement:{name}");
    OnReload();
  }
}
