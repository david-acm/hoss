using System.Net.Http.Json;
using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.JoinGame;
using Hoss.Ui.Theme;

namespace Hoss.E2eTests;

/// <summary>
/// The landing page's quiet footer "Support Hoss" / "Apoya a Hoss" link (#362) on short phones (EN + ES, wood + neon,
/// with Records and the App Store button, and during Christmas season): fits without scrolling and opens SupportSheet.
/// On an iPhone the foot never wraps with a separator left hanging (#373). The game-won screen with support offered:
/// PLAY AGAIN + a hearted SUPPORT at the foot and HOME as an icon in the top-left corner, clear of the corner bar and the
/// screen's decorations, without scrolling.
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

  // Each visible row of the foot (links and dots, by their middle) as its items' kinds: no row starts or ends with a dot.
  private const string FootRows = """
    () => {
      const shown = e => { const r = e.getBoundingClientRect(), s = getComputedStyle(e); return r.width > 0 && r.height > 0 && s.display !== 'none' && s.visibility !== 'hidden'; };
      const items = [...document.querySelectorAll('footer.foot .whats-new-link, footer.foot .foot-dot, footer.foot .legal-links a, footer.foot .legal-links .dot')].filter(shown);
      const rows = [];
      for (const e of items) {
        const r = e.getBoundingClientRect(), y = (r.top + r.bottom) / 2;
        let row = rows.find(x => Math.abs(x.y - y) < 12);
        if (!row) rows.push(row = { y, items: [] });
        row.items.push({ x: r.left, dot: e.classList.contains('foot-dot') || e.classList.contains('dot') });
      }
      return rows.sort((a, b) => a.y - b.y).map(r => r.items.sort((a, b) => a.x - b.x).map(i => i.dot ? '.' : 'link').join(' '));
    }
    """;

  [Theory]
  [InlineData("wood", "en-US")]
  [InlineData("neon", "en-US")]
  [InlineData("wood", "es-MX")]
  [InlineData("neon", "es-MX")]
  public async Task NeverLeaveASeparatorHangingAtTheEndOfAFooterRowOnAnIphone(string theme, string locale)
  {
    using var flags = app.WithFlags(HossFeatures.TipJar, HossFeatures.Records, HossFeatures.Spanish);
    var page = await PhonePageAsync(390, 844, theme, locale, "");
    await page.GotoAsync("/", new() { WaitUntil = WaitUntilState.NetworkIdle });
    await Assertions.Expect(page.Locator("[data-testid=support-hoss-landing]")).ToBeVisibleAsync(new() { Timeout = 10_000 });

    var rows = await page.EvaluateAsync<string[]>(FootRows);

    rows.Should().NotBeEmpty();
    rows.Should().AllSatisfy(row => row.Should().NotStartWith(".").And.NotEndWith("."), $"foot rows {string.Join(" | ", rows)} ({theme}, {locale})");
    await Assertions.Expect(page.Locator("[data-testid=legal-links] a[href='/support']")).ToHaveTextAsync(locale == "en-US" ? "Help" : "Ayuda");
    await page.Context.CloseAsync();
  }

  [Fact]
  public async Task PutHomeInTheCornerAndSupportBesidePlayAgainOnTheGameWonScreen()
  {
    using var flags = app.WithFlags(HossFeatures.TipJar, HossFeatures.Spanish);
    var (code, alice) = await FinishedGameAsync();
    var path = $"/games/{code}/play?playerId={alice}";
    const string Prompt = "localStorage.setItem('hoss-tip-prompt', JSON.stringify({ v: 1, winsSinceShown: 2, shownCount: 0, lastShownAt: null, lastCountedGame: 1 }));";
    var problems = new List<string>();

    foreach (var season in new[] { Season.None, Season.Christmas })
    {
      using var inSeason = app.InSeason(season);
      foreach (var theme in new[] { "wood", "neon" })
      {
        foreach (var (name, width, height) in Screens.Viewports)
        {
          var page = await PhonePageAsync(width, height, theme, "en-US", Prompt, path);
          await page.GotoAsync(path);
          await Assertions.Expect(page.Locator("[data-testid=support-hoss]")).ToHaveTextAsync("SUPPORT", new() { Timeout = 10_000 });
          await Assertions.Expect(page.Locator(".actions button")).ToHaveCountAsync(2);
          var home = page.Locator("[data-testid=home-corner]");
          await Assertions.Expect(home).ToBeInViewportAsync(new() { Ratio = 1 });
          await Assertions.Expect(home).ToHaveAttributeAsync("aria-label", "Home");
          await page.WaitForTimeoutAsync(2500);   // the screen's entrance and the sparkles' burst settle

          var found = await page.EvaluateAsync<string[]>("""
            () => {
              const out = [], H = innerHeight;
              const R = e => e.getBoundingClientRect();
              const home = R(document.querySelector('[data-testid=home-corner]'));
              const near = ['[data-testid=corner-bar]', '[data-testid=sparkles] .star', '[data-testid=won-ribbon]', '.crown', '[data-testid=won-over]'];
              for (const sel of near) for (const e of document.querySelectorAll(sel)) {
                const r = R(e), s = getComputedStyle(e);
                if (r.width === 0 || s.display === 'none' || s.visibility === 'hidden') continue;
                const w = Math.min(r.right, home.right) - Math.max(r.left, home.left), h = Math.min(r.bottom, home.bottom) - Math.max(r.top, home.top);
                if (w > 0 && h > 0) out.push(`home overlaps ${sel}`);
              }
              for (const b of document.querySelectorAll('.actions button')) {
                const r = R(b);
                if (r.height < 44) out.push(`${b.dataset.testid} is ${r.height}px tall`);
                if (b.scrollWidth > b.clientWidth + 1) out.push(`${b.dataset.testid} label overflows`);
                const lines = new Set(), walk = document.createTreeWalker(b, NodeFilter.SHOW_TEXT);
                for (let t = walk.nextNode(); t; t = walk.nextNode()) {
                  const range = document.createRange();
                  range.selectNodeContents(t);
                  for (const x of range.getClientRects()) if (x.width > 1) lines.add(Math.round(x.top));
                }
                if (lines.size > 1) out.push(`${b.dataset.testid} label wraps onto ${lines.size} lines`);
              }
              if (document.documentElement.scrollHeight > H) out.push(`scrolls ${document.documentElement.scrollHeight} of ${H}`);
              if (document.documentElement.scrollWidth > innerWidth) out.push('scrolls sideways');
              return out;
            }
            """);
          problems.AddRange(found.Select(p => $"{season} {theme} {name}: {p}"));
          await page.Context.CloseAsync();
        }
      }
    }

    problems.Should().BeEmpty(string.Join("; ", problems));
  }

  private async Task<IPage> PhonePageAsync(int width, int height, string theme, string locale, string storage, string? seatPath = null)
  {
    var phone = width < 500;
    var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = width, Height = height },
      HasTouch = phone,
      IsMobile = phone,
      UserAgent = phone ? IphoneUa : null,
      Locale = locale,
    });
    var lang = locale.StartsWith("es", StringComparison.Ordinal)
      ? "localStorage.setItem('hoss-settings', JSON.stringify({ language: 'es' }));"
      : "";
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}'); {lang} {storage}");
    if (seatPath is not null)
      await SeatBook.RememberIn(context, seatPath);
    return await context.NewPageAsync();
  }

  /// <summary>Four people play a game to the end through the API (as SummaryShould does): North-South (Alice's side) win.</summary>
  private async Task<(string Code, int Alice)> FinishedGameAsync()
  {
    using var api = app.Api();
    var code = await SummaryShould.CreateGameAsync(api);
    var ids = new Dictionary<int, int>();
    foreach (var (name, team) in new[] { ("Alice", "NorthSouth"), ("Bob", "EastWest"), ("Carol", "NorthSouth"), ("Dave", "EastWest") })
    {
      var joined = await SummaryShould.ReadAsync<JoinGameResponse>(await api.PostAsJsonAsync($"/api/games/{code}/players", new { name, team }));
      ids[joined.Seat] = joined.PlayerId;
    }

    foreach (var id in ids.Values)
      (await api.PostAsync($"/api/games/{code}/players/{id}/ready", null)).EnsureSuccessStatusCode();

    for (var hand = 1; (await SummaryShould.GameAsync(api, code)).Stage != GameStage.Finished; hand++)
    {
      hand.Should().BeLessThan(60);
      await SummaryShould.PlayHandAsync(api, code, ids);
    }

    return (code, ids[0]);
  }
}
