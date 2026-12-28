using Hoss.Features.GetFeatures;
using Hoss.Ui.Theme;

namespace Hoss.E2eTests;

/// <summary>
/// The landing page's App Store download button (#315) in a real browser: visible on iPhone and iPad mobile web with
/// the Hoss App Store URL (Apple ID 6846854536), hidden on desktop and Android, and fitting cleanly without overlapping
/// controls or causing unwanted scrolling (including during the Christmas season).
/// </summary>
public sealed partial class GreetingShould
{
  private const string ExpectedUrl = "https://apps.apple.com/app/id6846854536";

  private const string IphoneUa =
    "Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Mobile/15E148 Safari/604.1";

  private const string IpadUa =
    "Mozilla/5.0 (iPad; CPU OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Mobile/15E148 Safari/604.1";

  private const string DesktopMacUa =
    "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

  private const string AndroidUa =
    "Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36";

  [Theory]
  [InlineData(393, 852, "wood", "en-US", IphoneUa, "Download in the App Store")]
  [InlineData(393, 852, "neon", "en-US", IphoneUa, "Download in the App Store")]
  [InlineData(393, 852, "wood", "es-MX", IphoneUa, "Descargar en el App Store")]
  [InlineData(820, 1180, "wood", "en-US", IpadUa, "Download in the App Store")]
  public async Task ShowAppStoreButtonOnIosMobileWithoutScrolling(
    int width, int height, string theme, string locale, string userAgent, string expectedText)
  {
    using var flags = app.WithFlags(HossFeatures.Spanish);
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = width, Height = height },
      HasTouch = true,
      IsMobile = width < 500,
      UserAgent = userAgent,
      Locale = locale,
    });
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
    var page = await context.NewPageAsync();
    await page.GotoAsync("/", new() { WaitUntil = WaitUntilState.NetworkIdle });

    var button = page.Locator("[data-testid=app-store-button]");
    await Assertions.Expect(button).ToBeVisibleAsync(new() { Timeout = 10_000 });
    await Assertions.Expect(button).ToHaveAttributeAsync("href", ExpectedUrl);
    await Assertions.Expect(button).ToHaveAttributeAsync("target", "_blank");
    await Assertions.Expect(button).ToContainTextAsync(expectedText);

    await Assertions.Expect(button).ToBeInViewportAsync(new() { Ratio = 1 });
    await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeInViewportAsync(new() { Ratio = 1 });

    var scrollHeight = await page.EvaluateAsync<int>("() => document.documentElement.scrollHeight");
    var innerHeight = await page.EvaluateAsync<int>("() => window.innerHeight");
    scrollHeight.Should().BeLessThanOrEqualTo(innerHeight, $"landing page at {width}x{height} ({theme}, {locale}) should not scroll");

    var btnBox = (await button.BoundingBoxAsync())!;
    var codeBox = (await page.Locator("[data-testid=code-join]").BoundingBoxAsync())!;
    var legalBox = (await page.Locator("[data-testid=legal-links]").BoundingBoxAsync())!;
    btnBox.Y.Should().BeGreaterThanOrEqualTo(codeBox.Y + codeBox.Height - 1, "App Store button should not overlap code-join");
    if (width < 720)
      legalBox.Y.Should().BeGreaterThanOrEqualTo(btnBox.Y + btnBox.Height - 1, "App Store button should not overlap legal links on phones");
  }

  /// <summary>While a field has the focus the on-screen keyboard takes half the screen, so the button steps aside.</summary>
  [Fact]
  public async Task HideAppStoreButtonWhileAFieldHasTheFocus()
  {
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = 393, Height = 852 },
      HasTouch = true,
      IsMobile = true,
      UserAgent = IphoneUa,
    });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/", new() { WaitUntil = WaitUntilState.NetworkIdle });
    var button = page.Locator("[data-testid=app-store-button]");
    await Assertions.Expect(button).ToBeVisibleAsync(new() { Timeout = 10_000 });

    foreach (var field in new[] { "#code", "#name" })
    {
      await page.Locator(field).TapAsync();
      await Assertions.Expect(button).ToBeHiddenAsync();

      await page.Locator(field).BlurAsync();
      await Assertions.Expect(button).ToBeVisibleAsync();
    }
  }

  [Fact]
  public async Task ShowAppStoreButtonOnIpadosDesktopClassSafari()
  {
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = 820, Height = 1180 },
      HasTouch = true,
      UserAgent = DesktopMacUa,
    });
    await context.AddInitScriptAsync(
      "Object.defineProperty(navigator, 'platform', { get: () => 'MacIntel' });" +
      "Object.defineProperty(navigator, 'maxTouchPoints', { get: () => 5 });");
    var page = await context.NewPageAsync();
    await page.GotoAsync("/", new() { WaitUntil = WaitUntilState.NetworkIdle });

    var button = page.Locator("[data-testid=app-store-button]");
    await Assertions.Expect(button).ToBeVisibleAsync(new() { Timeout = 10_000 });
    await Assertions.Expect(button).ToHaveAttributeAsync("href", ExpectedUrl);
  }

  [Theory]
  [InlineData(1280, 800, DesktopMacUa, false)]
  [InlineData(393, 852, AndroidUa, true)]
  public async Task HideAppStoreButtonOnDesktopAndAndroid(int width, int height, string userAgent, bool mobile)
  {
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = width, Height = height },
      HasTouch = mobile,
      IsMobile = mobile,
      UserAgent = userAgent,
    });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/", new() { WaitUntil = WaitUntilState.NetworkIdle });
    await page.Locator("[data-testid=play-friends]").WaitForAsync(new() { Timeout = 10_000 });
    await Task.Delay(300);

    (await page.Locator("[data-testid=app-store-button]").CountAsync()).Should().Be(0);
  }

  [Theory]
  [InlineData("wood", 393, 852)]
  [InlineData("neon", 393, 852)]
  [InlineData("wood", 393, 659)]
  public async Task FitOnIosMobileDuringChristmasSeason(string theme, int width, int height)
  {
    using var season = app.InSeason(Season.Christmas);
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = width, Height = height },
      HasTouch = true,
      IsMobile = true,
      UserAgent = IphoneUa,
    });
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
    var page = await context.NewPageAsync();
    await page.GotoAsync("/", new() { WaitUntil = WaitUntilState.NetworkIdle });

    var button = page.Locator("[data-testid=app-store-button]");
    await Assertions.Expect(button).ToBeVisibleAsync(new() { Timeout = 10_000 });
    await Assertions.Expect(button).ToBeInViewportAsync(new() { Ratio = 1 });
    await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeInViewportAsync(new() { Ratio = 1 });

    var scrollHeight = await page.EvaluateAsync<int>("() => document.documentElement.scrollHeight");
    var innerHeight = await page.EvaluateAsync<int>("() => window.innerHeight");
    scrollHeight.Should().BeLessThanOrEqualTo(innerHeight, $"Christmas landing page on iPhone {width}x{height} ({theme}) should not scroll");
  }
}
