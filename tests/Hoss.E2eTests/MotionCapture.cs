using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Hoss.E2eTests;

/// <summary>
/// A timed recording of one page (#413): every frame Chromium paints, with the time it was painted, through the DevTools
/// screencast (<c>Page.startScreencast</c>), so a motion check can show what the player saw beside the moments it measured.
/// Frames are taken as the page paints them, never on a timer; their times are wall-clock milliseconds, the same clock as
/// <c>performance.timeOrigin + performance.now()</c> in the page.
/// </summary>
public sealed class MotionCapture : IAsyncDisposable
{
  private readonly ICDPSession _cdp;
  private readonly ConcurrentQueue<(double At, byte[] Jpeg)> _frames = new();

  private MotionCapture(ICDPSession cdp) => _cdp = cdp;

  /// <summary>The folder a check's capture goes in: <c>test-results/motion/&lt;check&gt;/&lt;variant&gt;</c>, uploaded with the E2E results.</summary>
  public static string DirectoryOf(string check, string variant) =>
    Path.Combine(Screens.RepositoryRoot(), "test-results", "motion", check, variant);

  /// <summary>Starts recording <paramref name="page"/> at its viewport's size (one CSS pixel a frame pixel).</summary>
  public static async Task<MotionCapture> StartAsync(IPage page)
  {
    var cdp = await page.Context.NewCDPSessionAsync(page);
    var capture = new MotionCapture(cdp);
    cdp.Event("Page.screencastFrame").OnEvent += (_, frame) =>
    {
      if (frame is not { } f)
        return;
      var at = f.GetProperty("metadata").GetProperty("timestamp").GetDouble() * 1000;
      capture._frames.Enqueue((at, Convert.FromBase64String(f.GetProperty("data").GetString()!)));
      _ = cdp.SendAsync("Page.screencastFrameAck", new() { ["sessionId"] = f.GetProperty("sessionId").GetInt32() });
    };
    var size = page.ViewportSize!;
    await cdp.SendAsync("Page.startScreencast", new()
    {
      ["format"] = "jpeg", ["quality"] = 80, ["maxWidth"] = size.Width, ["maxHeight"] = size.Height, ["everyNthFrame"] = 1,
    });
    return capture;
  }

  /// <summary>The frames painted from <paramref name="from"/> to <paramref name="to"/> (wall-clock ms), oldest first.</summary>
  public IReadOnlyList<(double At, byte[] Jpeg)> Between(double from, double to) =>
    _frames.Where(f => f.At >= from && f.At <= to).OrderBy(f => f.At).ToList();

  /// <summary>
  /// Writes the frames from <paramref name="zero"/> - 300 ms to <paramref name="until"/> + 800 ms into
  /// <paramref name="directory"/>: each as <c>frames/+NNNN.jpg</c> (ms from <paramref name="zero"/>), and a strip of up to
  /// <paramref name="count"/> of them as <c>strip.png</c>, each frame labelled with its time and the nearest of
  /// <paramref name="moments"/> drawn on the frame painted right after it. The strip is laid out in a page of its own and
  /// screenshot by <paramref name="browser"/>, so it needs no image library.
  /// </summary>
  public async Task WriteAsync(IBrowser browser, string directory, double zero, double until,
    IReadOnlyList<(string Name, double At)> moments, int count = 24)
  {
    var frames = Between(zero - 300, until + 800).ToList();
    var folder = Path.Combine(directory, "frames");
    if (Directory.Exists(folder))
      Directory.Delete(folder, recursive: true);
    Directory.CreateDirectory(folder);
    foreach (var (at, jpeg) in frames)
      await File.WriteAllBytesAsync(Path.Combine(folder, $"{Offset(at - zero)}.jpg"), jpeg);
    if (frames.Count == 0)
      return;

    // Evenly spread frames, plus the first frame painted at or after each moment: the moment itself is always in the strip.
    var picked = Enumerable.Range(0, Math.Min(count, frames.Count))
      .Select(i => frames.Count <= count ? i : (int)Math.Round(i * (frames.Count - 1) / (double)(count - 1)))
      .ToHashSet();
    var tags = new Dictionary<int, List<string>>();
    foreach (var (name, at) in moments)
    {
      var index = frames.FindIndex(f => f.At >= at) is var i and >= 0 ? i : frames.Count - 1;
      picked.Add(index);
      (tags.TryGetValue(index, out var list) ? list : tags[index] = []).Add(name);
    }

    var html = new StringBuilder("""
      <!doctype html><meta charset="utf-8"><style>
      body { margin: 0; padding: 12px; background: #202020; color: #f0f0f0; font: 12px system-ui, sans-serif; width: max-content; }
      .strip { display: grid; grid-template-columns: repeat(8, 130px); gap: 8px; }
      figure { margin: 0; } img { width: 130px; display: block; border: 2px solid #404040; }
      figure.moment img { border-color: #ffb000; }
      figcaption { margin-top: 2px; } b { color: #ffb000; display: block; }
      </style><div class="strip">
      """);
    foreach (var index in picked.Order())
    {
      var (at, jpeg) = frames[index];
      var tag = tags.TryGetValue(index, out var names) ? string.Join("", names.Select(n => $"<b>{n}</b>")) : "";
      html.Append(CultureInfo.InvariantCulture,
        $"<figure class=\"{(tag.Length > 0 ? "moment" : "")}\"><img src=\"data:image/jpeg;base64,{Convert.ToBase64String(jpeg)}\">"
        + $"<figcaption>{Offset(at - zero)} ms{tag}</figcaption></figure>");
    }
    html.Append("</div>");

    await using var context = await browser.NewContextAsync(new() { ViewportSize = new() { Width = 1200, Height = 800 } });
    var page = await context.NewPageAsync();
    await page.SetContentAsync(html.ToString());
    await page.WaitForFunctionAsync("() => [...document.images].every(i => i.complete)");
    await page.ScreenshotAsync(new() { Path = Path.Combine(directory, "strip.png"), FullPage = true });
  }

  /// <summary>Milliseconds as a signed, zero-padded, sortable label: +0420, -0120.</summary>
  public static string Offset(double ms) =>
    (ms < 0 ? "-" : "+") + Math.Abs(Math.Round(ms)).ToString("0000", CultureInfo.InvariantCulture);

  public async ValueTask DisposeAsync()
  {
    try
    {
      await _cdp.SendAsync("Page.stopScreencast");
      await _cdp.DetachAsync();
    }
    catch (PlaywrightException)
    {
      // The page already closed: nothing left to stop.
    }
  }
}
