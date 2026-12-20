using Hoss.Ui;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Hoss.UiTests;

public sealed class SupporterMemoryShould : UiTest
{
  private SupporterMemory Memory => Services.GetRequiredService<SupporterMemory>();

  [Fact]
  public async Task NotBeASupporterWhenReadingStorageFails()
  {
    JSInterop.Setup<string?>("localStorage.getItem", SupporterMemory.StorageKey).SetException(new JSException("no storage"));

    (await Memory.IsSupporterAsync()).Should().BeFalse();
  }

  [Fact]
  public async Task KeepTheThankYouWhenWritingStorageFails()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    JSInterop.SetupVoid("localStorage.setItem", i => Equals(i.Arguments[0], SupporterMemory.StorageKey)).SetException(new JSException("full"));
    var changed = 0;
    Memory.Changed += () => changed++;

    var thank = () => Memory.ThankAsync();

    await thank.Should().NotThrowAsync();
    changed.Should().Be(0, "nothing was stored, so nothing changed on the device");
    (await Memory.IsSupporterAsync()).Should().BeTrue("this session still remembers the completed tip");
  }

  [Fact]
  public async Task NotWriteTheSupporterKeyWhenTipJarIsOff()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = false });
    var changed = 0;
    Memory.Changed += () => changed++;

    await Memory.ThankAsync();

    JSInterop.Invocations.Should().NotContain(i => i.Identifier == "localStorage.setItem");
    changed.Should().Be(0);
  }
}
