using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>
/// Whether this device has seen the newcomer pairing reveal at game start (localStorage, as
/// <see cref="ReactionHintMemory"/> keeps the reaction peek): shown once per device when a seated newcomer
/// starts their first game, so returning players jump straight into play. It holds a fixed word and nothing
/// about the player. Best effort: without storage it never shows (it could not be remembered and would replay
/// every game).
/// </summary>
public sealed class PairingRevealMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-pairing-reveal";

  /// <summary>What is stored once the pairing reveal has been shown.</summary>
  public const string Shown = "shown";

  /// <summary>Whether the pairing reveal has shown on this device; true too when storage can't be read.</summary>
  public async Task<bool> SeenAsync()
  {
    try
    {
      return await js.InvokeAsync<string?>("localStorage.getItem", StorageKey) is not null;
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return true;
    }
  }

  public async Task RememberAsync()
  {
    try
    {
      await js.InvokeVoidAsync("localStorage.setItem", StorageKey, Shown);
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      // no storage: shown for this visit only
    }
  }
}
