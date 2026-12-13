using System.Text.Json;
using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>The seat this browser last took in a game that was still going.</summary>
public sealed record RememberedSeat(int GameId, int PlayerId, string Name, string? Token = null);

/// <summary>
/// Remembers this browser's seat (localStorage, as <c>HossThemeProvider</c> keeps the theme), so a player who
/// navigated away finds the way back from the landing page. Best effort: without storage nothing is remembered.
/// </summary>
public sealed class SeatMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-seat";

  private RememberedSeat? _written;

  /// <summary>Keeps <paramref name="gameId"/> as this browser's game; the same seat again writes nothing.</summary>
  public async Task RememberAsync(int gameId, int playerId, string name)
  {
    var seat = new RememberedSeat(gameId, playerId, name);
    if (seat == _written)
      return;

    if (await TryAsync(() => js.InvokeVoidAsync("localStorage.setItem", StorageKey, JsonSerializer.Serialize(seat, JsonSerializerOptions.Web)).AsTask()))
      _written = seat;
  }

  /// <summary>The remembered seat, or null when there is none (or it can't be read).</summary>
  public async Task<RememberedSeat?> RecallAsync()
  {
    string? stored = null;
    await TryAsync(async () => stored = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey));
    if (string.IsNullOrWhiteSpace(stored))
      return null;

    try
    {
      return JsonSerializer.Deserialize<RememberedSeat>(stored, JsonSerializerOptions.Web) is { GameId: > 0, Name: not null } seat ? seat : null;
    }
    catch (JsonException)
    {
      return null;
    }
  }

  public async Task ForgetAsync()
  {
    _written = null;
    await TryAsync(() => js.InvokeVoidAsync("localStorage.removeItem", StorageKey).AsTask());
  }

  private static async Task<bool> TryAsync(Func<Task> call)
  {
    try
    {
      await call();
      return true;
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return false;   // no storage (private mode, a host without it): nothing is remembered
    }
  }
}
