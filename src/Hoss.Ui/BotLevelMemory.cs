using Hoss.Domain;
using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>
/// The bot level this browser picked last (localStorage, as <see cref="SeatMemory"/> keeps the seat): the level sheet
/// highlights it and tags it LAST TIME, but still asks. Best effort: without storage nothing is remembered.
/// </summary>
public sealed class BotLevelMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-bot-level";

  /// <summary>The level picked last, or null the first time (or when storage holds nothing this build knows).</summary>
  public async Task<BotLevel?> RecallAsync()
  {
    try
    {
      var stored = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
      return Enum.TryParse<BotLevel>(stored, out var level) && Enum.IsDefined(level) ? level : null;
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return null;
    }
  }

  public async Task RememberAsync(BotLevel level)
  {
    try
    {
      await js.InvokeVoidAsync("localStorage.setItem", StorageKey, level.ToString());
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      // no storage (private mode, a host without it): nothing is remembered
    }
  }
}
