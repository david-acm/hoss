namespace Hoss.Features.GetFeatures;

/// <summary>
/// The feature flags as this process sees them now, one instance per process: the web host keeps it up to date from
/// Microsoft.FeatureManagement, the iOS app from <c>GET /api/features</c>. Starts at <see cref="HossFeatures.Defaults"/>;
/// a name a source leaves out keeps its default, a name it doesn't know is ignored. <see cref="Changed"/> may be raised
/// on any thread.
/// </summary>
public sealed class FeatureFlags
{
  /// <summary>Every flag's value now, one per name of <see cref="HossFeatures"/>.</summary>
  public IReadOnlyDictionary<string, bool> All => throw new NotImplementedException();

  /// <summary>Whether a flag is on; a name <see cref="HossFeatures"/> does not define is off.</summary>
  public bool IsOn(string name) => throw new NotImplementedException();

  /// <summary>Takes a source's values; raises <see cref="Changed"/> (and answers true) only when a flag changed.</summary>
  public bool Set(IReadOnlyDictionary<string, bool> values)
  {
    Changed?.Invoke();
    throw new NotImplementedException();
  }

  public event Action? Changed;
}
