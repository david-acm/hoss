using Hoss.Features.GetGame;
using Microsoft.JSInterop;

namespace Hoss.Ui.Records;

/// <summary>
/// The player's record on this device (Records, owner decision 6), in localStorage as <see cref="RecordBook"/> JSON.
/// </summary>
public sealed class RecordMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-records";

  private readonly IJSRuntime _js = js;

  public Task<RecordBook?> RecallAsync() => throw new NotImplementedException();

  public Task<RecordUpdate?> CountAsync(GameResponse game, int playerId) => throw new NotImplementedException();
}
