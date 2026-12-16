using Hoss.Ui.Pages;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using Microsoft.JSInterop;

namespace Hoss.UiTests.Seasons;

/// <summary>
/// The wise men's two passes (the owner's request): wwwroot/hoss-wise-men.js measures the logo and lifts the upper lane
/// while the landing page is open, and lets go when it leaves. Without a browser both passes keep to the low band and
/// nothing escapes.
/// </summary>
public sealed class WiseMenPassesShould : UiTest
{
  private const string Module = "./_content/Hoss.Ui/hoss-wise-men.js";
  private static readonly SeasonLook Folk = new(Season.Christmas, SeasonStyle.Folk);

  [Fact]
  public async Task MeasureTheLogoWhileTheLandingPageIsOpen()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("start", _ => true).SetVoidResult();
    module.SetupVoid("stop", _ => true).SetVoidResult();
    var cut = Render<Home>(p => p.AddCascadingValue(Folk));
    cut.WaitForAssertion(() => module.VerifyInvoke("start"));

    await DisposeComponentsAsync();

    module.VerifyInvoke("stop");
  }

  [Fact]
  public void WalkTheLowBandWhenTheLogoCannotBeMeasured()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("start", _ => true).SetException(new JSException("no layout here"));

    var cut = Render<Home>(p => p.AddCascadingValue(Folk));

    cut.WaitForAssertion(() => module.VerifyInvoke("start"));
    cut.Find("[data-testid=wise-men]").QuerySelectorAll("svg.king").Should().HaveCount(3);
  }

  [Fact]
  public async Task LeaveQuietlyWhenThePageIsAlreadyGone()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("start", _ => true).SetVoidResult();
    module.SetupVoid("stop", _ => true).SetException(new JSException("the page was reloaded"));
    var cut = Render<Home>(p => p.AddCascadingValue(Folk));
    cut.WaitForAssertion(() => module.VerifyInvoke("start"));

    var leave = async () => await DisposeComponentsAsync();

    await leave.Should().NotThrowAsync();
  }
}
