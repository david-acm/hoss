using System.Text.Json;
using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Hoss.UiTests;

public sealed class TipPromptMemoryShould : UiTest
{
  private TipPromptMemory Memory => Services.GetRequiredService<TipPromptMemory>();

  [Fact]
  public async Task DoNothingWhenTipJarIsOff()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = false });

    (await Memory.OnWinAsync(42)).Should().BeNull();
    JSInterop.Invocations.Should().NotContain(i =>
      i.Identifier == "localStorage.getItem" || i.Identifier == "localStorage.setItem");
  }

  [Fact]
  public async Task SkipAlreadyCountedGameOnReload()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = true });
    var stored = JsonSerializer.Serialize(new TipPromptState(1, 2, 0, null, 42), JsonSerializerOptions.Web);
    JSInterop.Setup<string?>("localStorage.getItem", TipPromptMemory.StorageKey).SetResult(stored);

    (await Memory.OnWinAsync(42)).Should().BeNull();
    JSInterop.Invocations.Should().NotContain(i => i.Identifier == "localStorage.setItem");
  }

  [Fact]
  public async Task StartOverWhenStoredJsonIsCorrupt()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = true });
    JSInterop.Setup<string?>("localStorage.getItem", TipPromptMemory.StorageKey).SetResult("{not-json");

    (await Memory.OnWinAsync(77)).Should().BeNull();

    var write = JSInterop.Invocations.Last(i =>
      i.Identifier == "localStorage.setItem" && Equals(i.Arguments[0], TipPromptMemory.StorageKey));
    var saved = JsonSerializer.Deserialize<TipPromptState>((string)write.Arguments[1]!, JsonSerializerOptions.Web)!;
    saved.WinsSinceShown.Should().Be(1);
    saved.ShownCount.Should().Be(0);
    saved.LastCountedGame.Should().Be(77);
  }

  [Fact]
  public async Task HidePromptWhenWritingStorageFails()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = true });
    var stored = JsonSerializer.Serialize(new TipPromptState(1, 2, 0, null, 10), JsonSerializerOptions.Web);
    JSInterop.Setup<string?>("localStorage.getItem", TipPromptMemory.StorageKey).SetResult(stored);
    JSInterop.SetupVoid("localStorage.setItem", i => Equals(i.Arguments[0], TipPromptMemory.StorageKey))
      .SetException(new JSException("quota exceeded"));

    (await Memory.OnWinAsync(11)).Should().BeNull();
  }
}
