using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>The seat this browser last took in a game that was still going.</summary>
public sealed record RememberedSeat(int GameId, int PlayerId, string Name);

/// <summary>
/// Remembers this browser's seat (localStorage), so a player who navigated away finds the way back from the
/// landing page. Best effort: without storage nothing is remembered.
/// </summary>
public sealed class SeatMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-seat";

  public Task RememberAsync(int gameId, int playerId, string name) => throw new NotImplementedException();

  public Task<RememberedSeat?> RecallAsync() => throw new NotImplementedException();

  public Task ForgetAsync() => throw new NotImplementedException();

  private IJSRuntime Js => js;
}
