using System.Text.Json;

namespace Hoss.E2eTests;

/// <summary>
/// The privacy policy and support pages in a real browser: a frame of each in both themes at the three viewports
/// (they may scroll down, never sideways), the feedback button clear of their links and headings, and the landing
/// page's footer leading to them. The cookies the site sets are the ones the policy names.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class LegalPagesShould(HossAppFixture app)
{
  public static TheoryData<string, string> PagesAndThemes() => new()
  {
    { "privacy", "wood" }, { "privacy", "neon" }, { "support", "wood" }, { "support", "neon" },
  };

  [Theory]
  [MemberData(nameof(PagesAndThemes))]
  public async Task FitTheWidthOfEveryViewportInEitherTheme(string page, string theme)
  {
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"20-{page}-{theme}", $"/{page}",
      p => p.Locator("h1").WaitForAsync(), theme, scroll: true);
  }

  [Theory]
  [MemberData(nameof(PagesAndThemes))]
  public async Task KeepTheFeedbackButtonClearOfThePage(string page, string theme)
  {
    foreach (var (name, width, height) in Screens.Viewports)
    {
      await using var context = await app.Browser.NewContextAsync(new()
      {
        BaseURL = app.BaseUrl,
        ViewportSize = new() { Width = width, Height = height },
        ReducedMotion = ReducedMotion.Reduce,
      });
      await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
      var tab = await context.NewPageAsync();
      await tab.GotoAsync($"/{page}");
      await tab.Locator("h1").WaitForAsync();

      var at = $"/{page} at {name} {width}x{height} ({theme})";
      var check = await tab.EvaluateAsync<JsonElement>(FeedbackShould.Guard);
      check.GetProperty("missing").GetBoolean().Should().BeFalse($"{at} must show the feedback button");
      check.GetProperty("covered").EnumerateArray().Select(e => e.GetString()).Should().BeEmpty($"the feedback button must cover nothing on {at}");
      check.GetProperty("onTop").GetBoolean().Should().BeTrue($"nothing may cover the feedback button on {at}");
      check.GetProperty("inView").GetBoolean().Should().BeTrue($"the feedback button must sit inside the viewport on {at}");

      var heading = await tab.Locator("h1").BoundingBoxAsync();
      var button = await tab.Locator("[data-testid=feedback-button]").BoundingBoxAsync();
      (heading!.X + heading.Width <= button!.X || heading.Y >= button.Y + button.Height).Should().BeTrue($"the title must stay clear of the button on {at}");

      var overflow = await tab.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > innerWidth");
      overflow.Should().BeFalse($"{at} must not scroll sideways");
    }
  }

  [Fact]
  public async Task OpenFromTheLandingPagesFooter()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");

    await page.ClickAsync("[data-testid=legal-links] a[href='/privacy']");
    await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Privacy policy");

    await page.GotoAsync("/");
    await page.ClickAsync("[data-testid=legal-links] a[href='/support']");
    await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("Support");
  }

  /// <summary>The policy says the app itself sets only ASP.NET Core's antiforgery cookie; nothing for tracking.</summary>
  [Fact]
  public async Task SetNoCookieButTheAntiforgeryOne()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    foreach (var path in new[] { "/", "/privacy", "/support" })
    {
      await page.GotoAsync(path);
      await page.Locator("h1").WaitForAsync();
    }

    var cookies = await context.CookiesAsync();
    cookies.Select(c => c.Name).Should().OnlyContain(n => n.StartsWith(".AspNetCore.Antiforgery."));
  }
}
