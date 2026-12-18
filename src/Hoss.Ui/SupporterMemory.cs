using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>The cosmetic Supporter card back, remembered only on this device after a completed tip.</summary>
public sealed class SupporterMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-supporter";

  public event Action? Changed;

  public async Task<bool> IsSupporterAsync()
  {
    try
    {
      return await js.InvokeAsync<string?>("localStorage.getItem", StorageKey) == "true";
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return false;
    }
  }

  public async Task ThankAsync()
  {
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
