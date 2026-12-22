using System.Text.Json;

namespace Hoss.E2eTests;

/// <summary>
/// The privacy policy, support and how-to-play pages in a real browser: a frame of each in both themes at the three viewports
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
    { "how-to-play", "wood" }, { "how-to-play", "neon" }, { "como-jugar", "wood" }, { "como-jugar", "neon" },
  };

  /// <summary>
  /// The live page, in its theme: the guide's heading is already there in the served HTML (wood), before the circuit
  /// draws the page again. The router focuses the heading once it has (FocusOnNavigate).
  /// </summary>
  private static Task LiveAsync(IPage tab, string page, string theme) => tab.WaitForFunctionAsync("""
    ([served, theme]) => document.querySelector('h1') && (!served || document.activeElement?.tagName === 'H1')
      && getComputedStyle(document.documentElement).getPropertyValue('--hoss-page').includes('walnut') === (theme === 'wood')
    """, new object[] { page is "how-to-play" or "como-jugar", theme });

  [Theory]
  [MemberData(nameof(PagesAndThemes))]
  public async Task FitTheWidthOfEveryViewportInEitherTheme(string page, string theme)
  {
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"20-{page}-{theme}", $"/{page}",
      p => LiveAsync(p, page, theme), theme, scroll: true);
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
      await LiveAsync(tab, page, theme);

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

    await page.GotoAsync("/");
    await page.ClickAsync("[data-testid=how-to-play-link]");
    await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("How to play Hoss");
    await Assertions.Expect(page).ToHaveTitleAsync("How to play Hoss: bidding, trump and the bars");
  }

  /// <summary>The guide reads without any script, and stays on screen while the live page takes over.</summary>
  [Fact]
  public async Task ShowTheGuideBeforeAnyScriptRuns()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, JavaScriptEnabled = false });
    var page = await context.NewPageAsync();

    await page.GotoAsync("/how-to-play");

    await Assertions.Expect(page.Locator("h1")).ToHaveTextAsync("How to play Hoss");
    await Assertions.Expect(page.Locator("[data-testid=card-JS]").First).ToBeVisibleAsync();
  }

  [Fact]
  public async Task NeverBlankTheGuideAsThePageComesAlive()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    await context.AddInitScriptAsync("""
      document.addEventListener('DOMContentLoaded', () => {
        window.blanks = 0;
        new MutationObserver(() => { if (!document.querySelector('[data-testid=how-to-play] h1')) window.blanks++; })
          .observe(document.body, { childList: true, subtree: true });
      });
      """);
    var page = await context.NewPageAsync();
    await page.GotoAsync("/how-to-play");

    await page.ClickAsync("[data-testid=settings-button]");
    await Assertions.Expect(page.Locator("[data-testid=settings-sheet]")).ToBeVisibleAsync(new() { Timeout = 10_000 });

    (await page.EvaluateAsync<int>("() => window.blanks")).Should().Be(0);
  }

  /// <summary>The policy says the app itself sets only ASP.NET Core's antiforgery cookie; nothing for tracking.</summary>
  [Fact]
  public async Task SetNoCookieButTheAntiforgeryOne()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    foreach (var path in new[] { "/", "/privacy", "/support", "/how-to-play" })
    {
      await page.GotoAsync(path);
      await page.Locator("h1").WaitForAsync();
    }

    var cookies = await context.CookiesAsync();
    cookies.Should().ContainSingle().Which.Name.Should().StartWith(".AspNetCore.Antiforgery.");
  }
}
