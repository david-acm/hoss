using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>
/// The release notes this device has seen (localStorage, as <see cref="BotLevelMemory"/> keeps the bot level): the ids of
/// the newest day's notes, space-separated (<see cref="WhatsNew.ReleaseNotes.SeenMark"/>), written when the notes are
/// shown or the landing page's "New since you last played" card is dismissed. Best effort: without storage the card is
/// never offered (it could not be dismissed for good).
/// </summary>
public sealed class WhatsNewMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-whats-new";

  /// <summary>The ids seen (empty when nothing is stored), or null when storage can't be read.</summary>
  public async Task<IReadOnlySet<string>?> RecallAsync()
  {
    try
    {
      var stored = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
      return (stored ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return null;
    }
  }

  public async Task RememberAsync(string mark)
  {
    if (mark.Length == 0)
      return;
    try
    {
      await js.InvokeVoidAsync("localStorage.setItem", StorageKey, mark);
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      // no storage: the notes count as seen for this visit only
    }
  }
}
