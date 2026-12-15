namespace Hoss.Ui;

/// <summary>
/// Where this host's feature flags come from (docs/feature-flags.md). On the web the server keeps the process's
/// <see cref="Hoss.Features.GetFeatures.FeatureFlags"/> up to date itself, and nothing here is used. A host that is not
/// the server (the iOS app) passes <c>featuresFromApi</c> to <c>AddHossUi</c>: <c>Layout/FeatureFlagsKeeper</c> then reads
/// <c>GET /api/features</c> when the app opens and whenever the host calls <see cref="Request"/> (the app coming back to
/// the foreground), and keeps the last answer on the device (<see cref="FeatureMemory"/>).
/// </summary>
public sealed class FeatureFetch(bool fromApi = false)
{
  /// <summary>The flags are read from the server's <c>GET /api/features</c>.</summary>
  public bool FromApi => fromApi;

  /// <summary>Raised by <see cref="Request"/>, on the host's thread.</summary>
  public event Action? Requested;

  /// <summary>Asks for the flags to be read again (the app came back to the foreground).</summary>
  public void Request() => Requested?.Invoke();
}
