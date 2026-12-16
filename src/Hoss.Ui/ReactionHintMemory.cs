using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>
/// Whether this device has seen the reaction fan peek by itself (localStorage, as <see cref="WhatsNewMemory"/> keeps the
/// notes seen): the table shows that peek once per device, early in the first game where the player can react
/// (Pages/Game, <see cref="Table.ReactionHint"/>). It holds a fixed word and nothing about the player. Best effort:
/// without storage the fan never peeks (it could not be remembered, and would peek in every game).
/// </summary>
public sealed class ReactionHintMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-reaction-hint";

  /// <summary>What is stored once the fan has peeked.</summary>
  public const string Shown = "shown";

  /// <summary>Whether the fan has peeked on this device; true too when storage can't be read (so it never peeks).</summary>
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
      // no storage: it peeked for this visit only
    }
  }
}
