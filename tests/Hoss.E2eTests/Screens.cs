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

  public static string Directory { get; } = Path.Combine(RepositoryRoot(), "test-results", "screenshots");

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
    IReadOnlyDictionary<string, string>? storage = null, string? seatOf = null, bool touch = true, bool scroll = false)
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
      if (theme is not null)
        await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
      foreach (var (key, value) in storage ?? new Dictionary<string, string>())
        await context.AddInitScriptAsync($"localStorage.setItem({JsonSerializer.Serialize(key)}, {JsonSerializer.Serialize(value)});");
      var page = await context.NewPageAsync();
      await page.GotoAsync(path);
      await prepare(page);

      var file = Path.Combine(Directory, $"{step}-{name}.png");
      var png = await page.ScreenshotAsync(new() { Path = file, FullPage = true, Animations = ScreenshotAnimations.Disabled });

      var (pngWidth, pngHeight) = SizeOf(png);
      if (!scroll)
        pngHeight.Should().Be(height, $"{step} must not scroll vertically at {name} {width}x{height}");
      pngWidth.Should().Be(width, $"{step} must not scroll horizontally at {name} {width}x{height}");
    }
  }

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
    Console.WriteLine($"trump mark, {what}, {page.ViewportSize!.Width}x{page.ViewportSize.Height}: {mark.GetProperty("size")}px, {mark.GetProperty("free").GetDouble():P0} free");
    mark.GetProperty("present").GetBoolean().Should().BeTrue($"trump is shown on the felt for {what}");
    mark.GetProperty("free").GetDouble().Should().BeGreaterThanOrEqualTo(0.6,
      $"most of the trump watermark ({mark.GetProperty("size")}px) stays uncovered for {what} at {page.ViewportSize!.Width}x{page.ViewportSize.Height}");
    mark.GetProperty("over").EnumerateArray().Select(e => e.GetString()).Should().BeEmpty($"the watermark covers nothing for {what}");
  }

  /// <summary>Width and height from the PNG IHDR chunk.</summary>
  private static (int Width, int Height) SizeOf(byte[] png) =>
    (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)));

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    return AppContext.BaseDirectory;
  }
}
