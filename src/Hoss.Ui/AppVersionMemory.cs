using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>
/// Remembers which recommended iOS update version the player dismissed on this device (<c>localStorage</c>), so the
/// recommended modal does not nag repeatedly for the same version (issue 363). Best effort: without storage, dismissal
/// still holds for the current session.
/// </summary>
public sealed class AppVersionMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-update-dismissed";

  public async Task<string?> RecallAsync()
  {
    try
    {
      var stored = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
      return string.IsNullOrWhiteSpace(stored) ? null : stored.Trim();
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return null;
    }
  }

  public async Task RememberAsync(string version)
  {
    if (string.IsNullOrWhiteSpace(version))
      return;
    try
    {
      await js.InvokeVoidAsync("localStorage.setItem", StorageKey, version.Trim());
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      // no storage: dismissal still holds for the current session
    }
  }
}
