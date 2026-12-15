namespace Hoss.Features.GetFeatures;

/// <summary>
/// The feature flags as this process sees them now, one instance per process: the web host keeps it up to date from
/// Microsoft.FeatureManagement, the iOS app from <c>GET /api/features</c>. Starts at <see cref="HossFeatures.Defaults"/>;
/// a name a source leaves out keeps its default, a name it doesn't know is ignored. <see cref="Changed"/> may be raised
/// on any thread.
/// </summary>
public sealed class FeatureFlags
{
  private readonly Lock _setting = new();
  private IReadOnlyDictionary<string, bool> _values = HossFeatures.Defaults;

  /// <summary>Every flag's value now, one per name of <see cref="HossFeatures"/>.</summary>
  public IReadOnlyDictionary<string, bool> All => _values;

  /// <summary>Whether a flag is on; a name <see cref="HossFeatures"/> does not define is off.</summary>
  public bool IsOn(string name) => _values.TryGetValue(name, out var on) && on;

  /// <summary>Takes a source's values; raises <see cref="Changed"/> (and answers true) only when a flag changed.</summary>
  public bool Set(IReadOnlyDictionary<string, bool> values)
  {
    var next = HossFeatures.Defaults.ToDictionary(d => d.Key, d => values.TryGetValue(d.Key, out var on) ? on : d.Value);
    lock (_setting)
    {
      if (next.All(n => _values[n.Key] == n.Value))
        return false;
      _values = next;
    }

    Changed?.Invoke();
    return true;
  }

  public event Action? Changed;
}
