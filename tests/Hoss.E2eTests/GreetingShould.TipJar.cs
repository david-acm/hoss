using Hoss.Features.GetFeatures;
using Hoss.Ui.Theme;

namespace Hoss.E2eTests;

/// <summary>
/// The landing page's quiet footer "Support Hoss" / "Apoya a Hoss" link (#362) on short phones (EN + ES, wood + neon,
/// with Records and the App Store button, and during Christmas season): fits without scrolling and opens SupportSheet.
/// </summary>
public sealed partial class GreetingShould
{
  [Theory]
  [InlineData(375, 553, "wood", "en-US", "Support Hoss")]
  [InlineData(375, 553, "neon", "en-US", "Support Hoss")]
  [InlineData(360, 640, "wood", "es-MX", "Apoya a Hoss")]
  [InlineData(393, 659, "wood", "es-MX", "Apoya a Hoss")]
  public async Task FitLandingPageWithFooterSupportLinkOnShortPhones(
    int width, int height, string theme, string locale, string expectedText)
  {
    using var flags = app.WithFlags(HossFeatures.TipJar, HossFeatures.Records, HossFeatures.Spanish);
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = width, Height = height },
      HasTouch = true,
      IsMobile = true,
      UserAgent = IphoneUa,
      Locale = locale,
    });
    var lang = locale.StartsWith("es", StringComparison.Ordinal)
      ? "localStorage.setItem('hoss-settings', JSON.stringify({ language: 'es' }));"
      : "";
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}'); {lang}");
    var page = await context.NewPageAsync();
    await page.GotoAsync("/", new() { WaitUntil = WaitUntilState.NetworkIdle });

    var link = page.Locator("[data-testid=support-hoss-landing]");
    await Assertions.Expect(link).ToBeVisibleAsync(new() { Timeout = 10_000 });
    await Assertions.Expect(link).ToHaveTextAsync(expectedText);
    await Assertions.Expect(link).ToBeInViewportAsync(new() { Ratio = 1 });
    await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeInViewportAsync(new() { Ratio = 1 });

    var scrollHeight = await page.EvaluateAsync<int>("() => document.documentElement.scrollHeight");
    var innerHeight = await page.EvaluateAsync<int>("() => window.innerHeight");
    scrollHeight.Should().BeLessThanOrEqualTo(innerHeight, $"landing with footer Support Hoss link at {width}x{height} ({theme}, {locale}) should not scroll");

    var scrollWidth = await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth");
    var innerWidth = await page.EvaluateAsync<int>("() => window.innerWidth");
    scrollWidth.Should().BeLessThanOrEqualTo(innerWidth, $"footer at {width}x{height} ({locale}) should not overflow horizontally");

    await link.ClickAsync();
    await Assertions.Expect(page.Locator("[data-testid=support-sheet]")).ToBeVisibleAsync();
    await page.ClickAsync("[data-testid=close-support]");
    await Assertions.Expect(page.Locator("[data-testid=support-sheet]")).ToBeHiddenAsync();
  }

  [Theory]
  [InlineData("wood", "en-US", "Support Hoss")]
  [InlineData("neon", "es-MX", "Apoya a Hoss")]
  public async Task FitLandingPageWithFooterSupportLinkDuringChristmasWithoutScrolling(
    string theme, string locale, string expectedText)
  {
    using var season = app.InSeason(Season.Christmas);
    using var flags = app.WithFlags(HossFeatures.TipJar, HossFeatures.Records, HossFeatures.Spanish);
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = 393, Height = 659 },
      HasTouch = true,
      IsMobile = true,
      UserAgent = IphoneUa,
      Locale = locale,
    });
    var lang = locale.StartsWith("es", StringComparison.Ordinal)
      ? "localStorage.setItem('hoss-settings', JSON.stringify({ language: 'es' }));"
      : "";
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}'); {lang}");
    var page = await context.NewPageAsync();
    await page.GotoAsync("/", new() { WaitUntil = WaitUntilState.NetworkIdle });

    await Assertions.Expect(page.Locator("[data-testid=support-hoss-landing]")).ToHaveTextAsync(expectedText);
    await Assertions.Expect(page.Locator("[data-testid=support-hoss-landing]")).ToBeInViewportAsync(new() { Ratio = 1 });
    await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeInViewportAsync(new() { Ratio = 1 });

    var scrollHeight = await page.EvaluateAsync<int>("() => document.documentElement.scrollHeight");
    var innerHeight = await page.EvaluateAsync<int>("() => window.innerHeight");
    scrollHeight.Should().BeLessThanOrEqualTo(innerHeight, $"Christmas landing with Support Hoss link ({theme}, {locale}) should not scroll");
  }
}
