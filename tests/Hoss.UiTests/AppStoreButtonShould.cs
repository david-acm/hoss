using Hoss.Ui;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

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

  /// <summary>The button draws itself, whatever the page does when it hears that it shows.</summary>
  [Fact]
  public void ShowEvenWhenThePageRedrawsNothing()
  {
    EmulateIosMobile(true);
    var heard = 0;

    var cut = Render<AppStoreButton>(p => p.Add(b => b.OnShown, () => { heard++; }));

    cut.WaitForAssertion(() => cut.Find("[data-testid=app-store-button]").GetAttribute("href").Should().Be(ExpectedUrl));
    heard.Should().Be(1);
  }

  /// <summary>On a short phone the landing tightens to make room for the button (Home.razor.css), and only then.</summary>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void MakeRoomOnTheLandingOnlyForAButtonThatShows(bool isIosMobile)
  {
    EmulateIosMobile(isIosMobile);

    var cut = Render<Home>();

    cut.WaitForAssertion(() =>
    {
      cut.FindAll("[data-testid=app-store-button]").Should().HaveCount(isIosMobile ? 1 : 0);
      cut.Find(".landing").ClassList.Contains("has-app-store").Should().Be(isIosMobile);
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
    Services.AddSingleton(new ExternalLinks(open: _ => Task.CompletedTask));
    EmulateIosMobile(true);

    var cut = Render<Home>();

    cut.FindAll("[data-testid=app-store-button]").Should().BeEmpty();
  }

  [Fact]
  public void HideDownloadButtonWhenJsDetectionFails()
  {
    var module = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-app-store.js");
    module.Setup<bool>("isIosMobile").SetException(new JSException("disconnected"));

    var cut = Render<Home>();

    cut.FindAll("[data-testid=app-store-button]").Should().BeEmpty();
  }

  [Fact]
  public void HideDownloadButtonWhenListingIsUnavailable()
  {
    Services.AddSingleton(new AppStoreListing(null));
    EmulateIosMobile(true);

    var cut = Render<Home>();

    cut.FindAll("[data-testid=app-store-button]").Should().BeEmpty();
  }

  [Theory]
  [InlineData(null, null)]
  [InlineData("", null)]
  [InlineData("   ", null)]
  [InlineData("not-a-url", null)]
  [InlineData("http://apps.apple.com/app/id6846854536", null)]
  [InlineData("https://example.com/app/id6846854536", null)]
  [InlineData("https://apps.apple.com/", null)]
  [InlineData("6846854536", "https://apps.apple.com/app/id6846854536")]
  [InlineData("https://apps.apple.com/us/app/hoss/id6846854536", "https://apps.apple.com/us/app/hoss/id6846854536")]
  public void ValidateConfiguredAppStoreLinks(string? configured, string? expected)
  {
    var parsed = AppStoreListing.Parse(configured);
    var listing = new AppStoreListing(parsed);

    listing.Url?.ToString().Should().Be(expected);
    listing.Available.Should().Be(expected is not null);
  }
}
