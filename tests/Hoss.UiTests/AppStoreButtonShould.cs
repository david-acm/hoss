using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests;

/// <summary>
/// The landing page's App Store download button (#315): shown on iOS mobile browsers on playhoss.app, hidden on desktop,
/// Android, and inside the native iOS app itself, with English and Spanish wording matching the landing page.
/// </summary>
public sealed class AppStoreButtonShould : UiTest
{
  private const string ExpectedUrl = "https://apps.apple.com/app/id6846854536";

  private void EmulateIosMobile(bool isIosMobile)
  {
    var module = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-app-store.js");
    module.Setup<bool>("isIosMobile").SetResult(isIosMobile);
  }

  [Fact]
  public void ShowDownloadButtonOnIosMobileInEnglish()
  {
    EmulateIosMobile(true);

    var cut = Render<Home>();

    cut.WaitForAssertion(() =>
    {
      var link = cut.Find("[data-testid=app-store-button]");
      TextOf(link).Should().Be("Download in the App Store");
      link.GetAttribute("href").Should().Be(ExpectedUrl);
      link.GetAttribute("target").Should().Be("_blank");
      link.GetAttribute("rel").Should().Contain("noopener");
    });
  }

  [Fact]
  public void ShowDownloadButtonOnIosMobileInSpanish()
  {
    EmulateIosMobile(true);

    var cut = Render<Home>(p => p.AddCascadingValue(Words.Spanish));

    cut.WaitForAssertion(() =>
    {
      var link = cut.Find("[data-testid=app-store-button]");
      TextOf(link).Should().Be("Descargar en el App Store");
      link.GetAttribute("href").Should().Be(ExpectedUrl);
    });
  }

  [Fact]
  public void HideDownloadButtonOnDesktopAndAndroid()
  {
    EmulateIosMobile(false);

    var cut = Render<Home>();

    cut.FindAll("[data-testid=app-store-button]").Should().BeEmpty();
  }

  [Fact]
  public void HideDownloadButtonInsideTheNativeIosApp()
  {
    Services.AddSingleton(new ExternalLinks(ApiAddress.SameOrigin, _ => Task.CompletedTask));
    EmulateIosMobile(true);

    var cut = Render<Home>();

    cut.FindAll("[data-testid=app-store-button]").Should().BeEmpty();
  }
}
