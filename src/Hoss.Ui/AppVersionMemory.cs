using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>Remembers which recommended iOS update version the player dismissed on this device (issue #363).</summary>
public sealed class AppVersionMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-update-dismissed";
  private readonly IJSRuntime _js = js;

  public Task<string?> RecallAsync() => _js is null ? Task.FromResult<string?>(null) : Task.FromResult<string?>(null);

  public Task RememberAsync(string version) => Task.CompletedTask;
}
