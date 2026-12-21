using Hoss.Features.GetFeatures;
using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>The cosmetic Supporter card back, remembered only on this device after a completed tip.</summary>
public sealed class SupporterMemory(IJSRuntime js, FeatureFlags flags)
{
  public const string StorageKey = "hoss-supporter";

  private bool? _known;
  private Task<bool>? _inFlight;

  public event Action? Changed;

  public Task<bool> IsSupporterAsync()
  {
    if (_known is { } known)
      return Task.FromResult(known);
    return _inFlight ??= ReadAsync();
  }

  private async Task<bool> ReadAsync()
  {
    try
    {
      var value = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey) == "true";
      _known = value;
      return value;
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return false;
    }
    finally
    {
      _inFlight = null;
    }
  }

  public async Task ThankAsync()
  {
    // TipJar off (docs/feature-flags.md): hoss-supporter is neither read nor written.
    if (!flags.IsOn(HossFeatures.TipJar))
      return;
    _known = true;
    try
    {
      await js.InvokeVoidAsync("localStorage.setItem", StorageKey, "true");
      Changed?.Invoke();
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      // Storage being unavailable does not change the purchase outcome.
    }
  }
}
