using Hoss.Domain;
using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>The bot level this browser picked last (red-commit stub).</summary>
public sealed class BotLevelMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-bot-level";

  private readonly IJSRuntime _js = js;

  public Task<BotLevel?> RecallAsync() => throw new NotImplementedException();

  public Task RememberAsync(BotLevel level) => throw new NotImplementedException();
}
