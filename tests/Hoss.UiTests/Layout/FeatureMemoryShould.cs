using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Hoss.UiTests.Layout;

/// <summary>
/// The flags the iOS app keeps on the device (localStorage <c>hoss-features</c>): best effort, so a device without
/// storage, or with something there that is not ours, simply has none and the app uses the defaults.
/// </summary>
public sealed class FeatureMemoryShould : UiTest
{
  private FeatureMemory Memory => Services.GetRequiredService<FeatureMemory>();

  private void Stored(string? json) =>
    JSInterop.Setup<string?>("localStorage.getItem", FeatureMemory.StorageKey).SetResult(json);

  [Fact]
  public async Task RecallTheFlagsItKept()
  {
    Stored("""{"Music":false,"HardBot":true}""");

    var recalled = await Memory.RecallAsync();

    recalled.Should().Equal(new Dictionary<string, bool> { [HossFeatures.Music] = false, [HossFeatures.HardBot] = true });
  }

  [Fact]
  public async Task RecallNothingWhenNothingWasKept()
  {
    Stored(null);

    (await Memory.RecallAsync()).Should().BeNull();
  }

  [Fact]
  public async Task RecallNothingFromWhatIsNotOurs()
  {
    Stored("not json");

    (await Memory.RecallAsync()).Should().BeNull();
  }

  [Fact]
  public async Task RecallNothingWithoutStorage()
  {
    JSInterop.Setup<string?>("localStorage.getItem", FeatureMemory.StorageKey).SetException(new JSException("no storage"));

    (await Memory.RecallAsync()).Should().BeNull();
  }

  [Fact]
  public async Task KeepTheFlagsAsJson()
  {
    JSInterop.SetupVoid("localStorage.setItem", _ => true).SetVoidResult();

    await Memory.RememberAsync(new Dictionary<string, bool> { [HossFeatures.Music] = false });

    JSInterop.VerifyInvoke("localStorage.setItem").Arguments.Should().Equal(FeatureMemory.StorageKey, """{"Music":false}""");
  }

  [Fact]
  public async Task CarryOnWhenTheFlagsCannotBeKept()
  {
    JSInterop.SetupVoid("localStorage.setItem", _ => true).SetException(new JSException("quota"));

    var remember = () => Memory.RememberAsync(HossFeatures.Defaults);

    await remember.Should().NotThrowAsync();
  }
}
