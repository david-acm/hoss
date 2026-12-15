using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>
/// The feature flags the iOS app last read from the server (localStorage, as <see cref="SettingsMemory"/> keeps the
/// switches): <c>{"Music":true,"HardBot":false,...}</c>, so an app opened offline uses them rather than the defaults.
/// Only the app writes it (<see cref="FeatureFetch.FromApi"/>); the website keeps nothing. Best effort.
/// </summary>
public sealed class FeatureMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-features";

  public Task<IReadOnlyDictionary<string, bool>?> RecallAsync() => throw new NotImplementedException(js.ToString());

  public Task RememberAsync(IReadOnlyDictionary<string, bool> flags) => throw new NotImplementedException();
}
