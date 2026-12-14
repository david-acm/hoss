using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>The release notes this device has seen (localStorage).</summary>
public sealed class WhatsNewMemory(IJSRuntime js)
{
  public const string StorageKey = "hoss-whats-new";

  public Task<IReadOnlySet<string>?> RecallAsync() => throw new NotImplementedException();

  public Task RememberAsync(string mark) => throw new NotImplementedException(js.ToString());
}
