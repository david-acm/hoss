using System.Buffers.Binary;
using System.Text.Json;

namespace Hoss.E2eTests;

/// <summary>
/// Full-page screenshots at the three supported viewports, written to <c>test-results/screenshots</c>
/// at the repository root. A full-page PNG taller than its viewport means the screen scrolls.
/// </summary>
public static class Screens
{
  public static readonly (string Name, int Width, int Height)[] Viewports =
  [
    ("mobile", 390, 844),
    ("medium", 1280, 800),
    ("large", 1920, 1080),
  ];

  /// <summary>
  /// Short and narrow phones in portrait (the visible area with the browser's own bars): iPhone SE in Safari, a small
  /// Android, iPhone 15 in Safari and a folded Galaxy Z Fold cover screen.
  /// </summary>
  public static readonly (string Name, int Width, int Height)[] Phones =
  [
    ("se-safari", 375, 553),
    ("android-small", 360, 640),
    ("iphone-safari", 393, 659),
    ("fold", 344, 882),
  ];

  public static string Directory { get; } = Path.Join(RepositoryRoot(), "test-results", "screenshots");

  /// <summary>
  /// Opens <paramref name="path"/> in a fresh context per viewport, prepares it, and saves a frame. A
  /// <paramref name="theme"/> is stored in the browser first, as if the player had picked it before; so is each
  /// <paramref name="storage"/> entry (localStorage key and value), and the token of the seat the path opens.
  /// A page that may <paramref name="scroll"/> (the privacy policy, support) is only held to the viewport's width.
  /// <paramref name="viewports"/> replaces the three supported ones (e.g. <see cref="Phones"/>).
  /// </summary>
  public static Task CaptureAsync(IBrowser browser, string baseUrl, string step, string path, Func<IPage, Task> prepare,
    string? theme = null, IReadOnlyDictionary<string, string>? storage = null, bool scroll = false,
    IEnumerable<(string Name, int Width, int Height)>? viewports = null) =>
    CaptureAtAsync(browser, baseUrl, step, path, prepare, viewports ?? Viewports, theme, storage, touch: false, scroll: scroll);

  /// <summary>
  /// <see cref="CaptureAsync"/> at the given <paramref name="viewports"/>, on a touch screen unless <paramref name="touch"/> is off. The browser holds the seat
  /// of the page at <paramref name="seatOf"/> (the path itself unless given), as if it had played there before.
  /// </summary>
  public static async Task CaptureAtAsync(IBrowser browser, string baseUrl, string step, string path, Func<IPage, Task> prepare,
    IEnumerable<(string Name, int Width, int Height)> viewports, string? theme = null,
    IReadOnlyDictionary<string, string>? storage = null, string? seatOf = null, bool touch = true, bool scroll = false,
    SafeArea? safeArea = null)
  {
    System.IO.Directory.CreateDirectory(Directory);
    foreach (var (name, width, height) in viewports)
    {
      await using var context = await browser.NewContextAsync(new()
      {
        BaseURL = baseUrl,
        ViewportSize = new() { Width = width, Height = height },
        HasTouch = touch,
      });
      await SeatBook.RememberIn(context, seatOf ?? path);   // the seat's token, as the browser that took the seat holds it
      await SmokeDevice.HoldAsync(context);   // a live smoke run's screens stay out of the launch scorecard too
      if (theme is not null)
        await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
      foreach (var (key, value) in storage ?? new Dictionary<string, string>())
        await context.AddInitScriptAsync($"localStorage.setItem({JsonSerializer.Serialize(key)}, {JsonSerializer.Serialize(value)});");
      if (safeArea is not null)
        await context.AddInitScriptAsync(safeArea.Script);
      var page = await context.NewPageAsync();
      await page.GotoAsync(path);
      await prepare(page);

      var file = Path.Join(Directory, $"{step}-{name}.png");
      var png = await page.ScreenshotAsync(new() { Path = file, FullPage = true, Animations = ScreenshotAnimations.Disabled });

      var (pngWidth, pngHeight) = SizeOf(png);
      if (!scroll)
        pngHeight.Should().Be(height, $"{step} must not scroll vertically at {name} {width}x{height}");
      pngWidth.Should().Be(width, $"{step} must not scroll horizontally at {name} {width}x{height}");
      await SayGoodbyeAsync(page);
    }
  }

  /// <summary>
  /// Ends the page's circuit, as a browser does when a player closes the tab. Closing a Playwright context doesn't: the
  /// server then keeps the page for three minutes, and records two errors when it can't move it to a game that starts
  /// (<see cref="ScreensShould"/>). Blazor's own goodbye is a beacon, which nothing can wait for and a closing context may
  /// drop, so here it goes out as a request whose answer says that the server has let the page go. A page without a
  /// circuit has nothing to end.
  /// </summary>
  private static Task SayGoodbyeAsync(IPage page) => page.EvaluateAsync("""
    async () => {
      let sent;
      navigator.sendBeacon = (url, body) => { sent = fetch(url, { method: 'POST', body }); return true; };
      window.Blazor?.disconnect?.();
      await sent;
    }
    """);

  /// <summary>
  /// The trump watermark on the felt (design option C) as laid out now: whether it is there, the share of its glyph's
  /// box that no card on the felt covers (the trick, the taken trick, bids), and whatever the watermark paints over
  /// (a card's or button's middle that no longer reaches it). Owner: the suit must stay recognisable with a full trick
  /// on the table, so a clear majority of it stays free.
  /// </summary>
  public const string TrumpMarkFree = """
    () => {
      const mark = document.querySelector('[data-testid=trump-mark] svg');
      if (!mark) return { present: false, free: 0, over: [] };
      const m = mark.getBoundingClientRect(), area = m.width * m.height;
      const cards = [...document.querySelectorAll('.felt .playing-card, .felt .bid-card, .felt .placeholder')]
        .map(c => c.getBoundingClientRect()).filter(r => r.width > 1);
      // Cards on the felt don't overlap one another (PhoneFitShould), so their overlaps with the mark add up.
      const covered = cards.reduce((sum, r) =>
        sum + Math.max(0, Math.min(r.right, m.right) - Math.max(r.left, m.left)) * Math.max(0, Math.min(r.bottom, m.bottom) - Math.max(r.top, m.top)), 0);
      const over = [...document.querySelectorAll('.felt .playing-card, .game button:not(:disabled)')].filter(e => {
        const r = e.getBoundingClientRect();
        if (r.width < 1) return false;
        const t = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2);
        return t && t.closest('[data-testid=trump-mark]');
      }).map(e => e.dataset.testid ?? e.textContent.trim());
      return { present: true, free: area > 0 ? 1 - covered / area : 0, size: Math.round(m.width), over };
    }
    """;

  /// <summary>Checks <see cref="TrumpMarkFree"/>: the watermark is there, a clear majority (60%) of it free, painting over nothing.</summary>
  public static async Task AssertTrumpMarkClearAsync(IPage page, string what)
  {
    await page.Locator("[data-testid=trump-mark] svg").WaitForAsync(new() { Timeout = 10_000 });
    await page.EvaluateAsync("document.fonts.ready");
    var mark = await page.EvaluateAsync<JsonElement>(TrumpMarkFree);
    mark.GetProperty("present").GetBoolean().Should().BeTrue($"trump is shown on the felt for {what}");
    mark.GetProperty("free").GetDouble().Should().BeGreaterThanOrEqualTo(0.6,
      $"most of the trump watermark ({mark.GetProperty("size")}px) stays uncovered for {what} at {page.ViewportSize!.Width}x{page.ViewportSize.Height}");
    mark.GetProperty("over").EnumerateArray().Select(e => e.GetString()).Should().BeEmpty($"the watermark covers nothing for {what}");
  }

  /// <summary>
  /// How far (px) every sparkle on the game-won screen keeps from the title lines (GAME OVER, the series line, WE WIN!):
  /// a star at the end of GAME OVER read as touching it (owner, from the App Store screenshots), and a longer line
  /// (Spanish, a late hand) runs into it.
  /// </summary>
  public const int SparkleClearance = 16;

  /// <summary>
  /// The sparkles that come within <see cref="SparkleClearance"/> of a title line of the game-won screen, as
  /// "s1 by won-over (star 26,40 to 44,58, line 74,60 to 316,84)", once the screen has come in (every animation that
  /// ends has ended: the stars' burst, the lines rising in), so a star is measured at its resting place, the one a still
  /// frame or reduced motion shows.
  /// </summary>
  public const string SparklesByTheTitle = """
    async clearance => {
      await Promise.all(document.getAnimations().filter(a => a.effect?.getTiming().iterations !== Infinity).map(a => a.finished.catch(() => null)));
      const lines = [...document.querySelectorAll('[data-testid=won-over], [data-testid=won-series], [data-testid=won-headline]')]
        .map(e => ({ id: e.dataset.testid, r: e.getBoundingClientRect() }));
      const box = r => `${Math.round(r.left)},${Math.round(r.top)} to ${Math.round(r.right)},${Math.round(r.bottom)}`;
      const near = (a, b) => a.left < b.right + clearance && a.right > b.left - clearance
        && a.top < b.bottom + clearance && a.bottom > b.top - clearance;
      return [...document.querySelectorAll('[data-testid=game-won] [data-testid=sparkles] .star')]
        .map(s => ({ name: [...s.classList].find(c => /^s\d$/.test(c)), r: s.getBoundingClientRect() }))
        .filter(s => s.r.width > 0)
        .flatMap(s => lines.filter(l => near(s.r, l.r)).map(l =>
          `${s.name} by ${l.id} (star ${box(s.r)}, line ${box(l.r)})`));
    }
    """;

  /// <summary>Checks <see cref="SparklesByTheTitle"/>, as laid out now and again with reduced motion.</summary>
  public static async Task AssertSparklesClearOfTheTitleAsync(IPage page)
  {
    await page.Locator("[data-testid=won-headline]").WaitForAsync();
    await page.EvaluateAsync("document.fonts.ready");
    var size = $"{page.ViewportSize!.Width}x{page.ViewportSize.Height}";
    (await page.EvaluateAsync<string[]>(SparklesByTheTitle, SparkleClearance)).Should()
      .BeEmpty($"no sparkle comes within {SparkleClearance}px of the won screen's title at {size}");
    await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
    (await page.EvaluateAsync<string[]>(SparklesByTheTitle, SparkleClearance)).Should()
      .BeEmpty($"no sparkle comes within {SparkleClearance}px of the won screen's title at {size} with reduced motion");
    await page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.NoPreference });
  }

  /// <summary>
  /// An iPhone's unsafe bands, which Chromium never reports: the notch / Dynamic Island (or the status bar) on top and
  /// the home indicator below. <see cref="Script"/> stands in for <c>env(safe-area-inset-*)</c> through the theme's
  /// test hook (<c>--hoss-safe-area-test-*</c>, HossThemeProvider) and draws each band's edge as a dashed line, so a
  /// frame shows where the phone's hardware is.
  /// </summary>
  public sealed record SafeArea(int Top, int Bottom)
  {
    /// <summary>The iPhone 15/16 Pro held upright (393×852): the Dynamic Island band and the home indicator.</summary>
    public static SafeArea DynamicIsland { get; } = new(59, 34);

    public string Script => $$"""
      document.addEventListener('DOMContentLoaded', () => {
        const root = document.documentElement.style;
        root.setProperty('--hoss-safe-area-test-top', '{{Top}}px');
        root.setProperty('--hoss-safe-area-test-bottom', '{{Bottom}}px');
        for (const [edge, size] of [['top', {{Top}}], ['bottom', {{Bottom}}]]) {
          if (!size) continue;
          const line = document.createElement('div');
          line.dataset.safeAreaGuide = edge;
          line.style.cssText = 'position:fixed;left:0;right:0;height:0;border-top:1px dashed #ff00ff;'
            + 'z-index:2147483647;pointer-events:none;' + edge + ':' + size + 'px';
          document.body.appendChild(line);
        }
      });
      """;
  }

  /// <summary>
  /// Every control (button, link, field) and every line of text on the page, as laid out now, that reaches into the
  /// unsafe bands: above <c>top</c> or below the viewport's height less <c>bottom</c>. Decoration (aria-hidden) and
  /// backgrounds may go there; nothing a player taps or reads may.
  /// </summary>
  public const string InSafeAreaBands = """
    ([top, bottom]) => {
      const floor = innerHeight - bottom, found = [];
      const inBand = r => r.width > 1 && r.height > 1 && (r.top < top - .5 || r.bottom > floor + .5);
      const shown = e => !e.closest('[aria-hidden=true], [data-safe-area-guide]') && getComputedStyle(e).visibility !== 'hidden';
      const where = r => `${Math.round(r.top)}..${Math.round(r.bottom)}`;
      for (const e of document.querySelectorAll('button, a[href], input, textarea, select, [role=button]')) {
        const r = e.getBoundingClientRect();
        if (shown(e) && inBand(r)) found.push(`control ${e.dataset.testid ?? e.textContent.trim().slice(0, 30)} at ${where(r)}`);
      }
      const walk = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
      for (let n = walk.nextNode(); n; n = walk.nextNode()) {
        const parent = n.parentElement;
        if (!n.textContent.trim() || !parent || parent.closest('script, style') || !shown(parent)) continue;
        const range = document.createRange();
        range.selectNodeContents(n);
        const r = [...range.getClientRects()].find(inBand);
        if (r) found.push(`text "${n.textContent.trim().slice(0, 30)}" at ${where(r)}`);
      }
      return found;
    }
    """;

  /// <summary>Checks <see cref="InSafeAreaBands"/>: nothing a player taps or reads sits in the notch or home-indicator band.</summary>
  public static async Task AssertClearOfSafeAreaAsync(IPage page, SafeArea insets, string what)
  {
    await page.EvaluateAsync("document.fonts.ready");
    // Measured where things come to rest: a sheet sliding up starts below the screen.
    await page.EvaluateAsync("""
      () => Promise.all(document.getAnimations()
        .filter(a => a.effect?.getComputedTiming().iterations !== Infinity)
        .map(a => a.finished.catch(() => null)))
      """);
    var found =await page.EvaluateAsync<string[]>(InSafeAreaBands, new[] { insets.Top, insets.Bottom });
    found.Should().BeEmpty($"{what} keeps its controls and text out of the {insets.Top}px top and {insets.Bottom}px bottom bands");
  }

  /// <summary>Width and height from the PNG IHDR chunk.</summary>
  private static (int Width, int Height) SizeOf(byte[] png) =>
    (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)));

  internal static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Join(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    return AppContext.BaseDirectory;
  }
}
