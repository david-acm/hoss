using System.Text.Json;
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

  /// <summary>The flags kept on this device, or null when none are (or what is stored is not ours).</summary>
  public async Task<IReadOnlyDictionary<string, bool>?> RecallAsync()
  {
    try
    {
      var json = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
      return string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<Dictionary<string, bool>>(json);
    }
    catch (JsonException)
    {
      return null;
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return null;
    }
  }

  public async Task RememberAsync(IReadOnlyDictionary<string, bool> flags)
  {
    try
    {
      await js.InvokeVoidAsync("localStorage.setItem", StorageKey, JsonSerializer.Serialize(flags));
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      // no storage: the next launch offline uses the defaults
    }
  }
}
