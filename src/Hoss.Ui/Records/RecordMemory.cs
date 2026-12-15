using System.Text.Json;
using Hoss.Features.GetGame;
using Microsoft.JSInterop;

namespace Hoss.Ui.Records;

/// <summary>
/// The player's record on this device (Records, owner decision 6): localStorage <see cref="StorageKey"/>, the
/// <see cref="RecordBook"/> as JSON, read and written only here. Never sent anywhere. Best effort: without storage
/// nothing is counted (a record that can't be read is never overwritten), and a stored value that no longer parses
/// starts over. The last update of each game is kept for the circuit, so the game-won screen drawn again (a re-read,
/// a redraw) still shows what that game earned without counting it twice.
/// </summary>
public sealed class RecordMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-records";

  private readonly Dictionary<int, RecordUpdate> _updates = [];

  /// <summary>The record on this device (empty when none is stored), or null when storage can't be read.</summary>
  public async Task<RecordBook?> RecallAsync()
  {
    string? stored;
    try
    {
      stored = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return null;
    }

    if (string.IsNullOrWhiteSpace(stored))
      return RecordBook.Empty;
    try
    {
      return JsonSerializer.Deserialize<RecordBook>(stored, JsonSerializerOptions.Web) ?? RecordBook.Empty;
    }
    catch (JsonException)
    {
      return RecordBook.Empty;
    }
  }

  /// <summary>
  /// Counts <paramref name="game"/> (finished, as seat <paramref name="playerId"/> saw it) once on this device and
  /// answers what it earned; null when storage can't be read.
  /// </summary>
  public async Task<RecordUpdate?> CountAsync(GameResponse game, int playerId)
  {
    if (_updates.TryGetValue(game.GameId, out var seen))
      return seen;
    if (await RecallAsync() is not { } book)
      return null;

    var update = book.After(game, playerId);
    if (!update.Counted)
      return update;
    try
    {
      await js.InvokeVoidAsync("localStorage.setItem", StorageKey, JsonSerializer.Serialize(update.Book, JsonSerializerOptions.Web));
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return null;   // not kept: nothing to celebrate, and the next look tries again
    }

    _updates[game.GameId] = update;
    return update;
  }
}
