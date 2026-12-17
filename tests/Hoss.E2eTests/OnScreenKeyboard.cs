namespace Hoss.E2eTests;

/// <summary>
/// A phone's on-screen keyboard, which Chromium never shows: the height left above it while a field has the focus, on
/// an iPhone 15 (390×844 → about 450) and an iPhone SE in Safari (375×553 → about 290). iOS lays the keyboard over the
/// page (the layout viewport keeps its height; only the visual viewport shrinks), Android resizes the page to what is
/// left: <see cref="AssertAboveAsync"/> checks both on the phone that can be either, and the iOS way on the iPhone SE.
/// </summary>
public static class OnScreenKeyboard
{
  public static readonly (string Name, int Width, int Height, int Above, bool Resized)[] Phones =
  [
    ("mobile", 390, 844, 450, true),
    ("se-safari", 375, 553, 290, false),
  ];

  /// <summary>
  /// Every one of <paramref name="selectors"/> lies whole above the keyboard: first with the keyboard over the page (iOS),
  /// then, where <paramref name="resized"/>, with the page resized to the space left (Android), where it must not scroll
  /// either. A grey band stands for the keyboard in the frame saved as <paramref name="step"/>.
  /// </summary>
  public static async Task AssertAboveAsync(IPage page, int above, bool resized, string step, params string[] selectors)
  {
    var (width, height) = (page.ViewportSize!.Width, page.ViewportSize.Height);
    await page.EvaluateAsync("document.fonts.ready");
    foreach (var selector in selectors)
    {
      var box = (await page.Locator(selector).BoundingBoxAsync())!;
      box.Y.Should().BeGreaterThanOrEqualTo(0, $"{selector} is on screen at {width}x{height}");
      (box.Y + box.Height).Should().BeLessThanOrEqualTo(above, $"{selector} sits above an iPhone's keyboard at {width}x{height}");
    }

    System.IO.Directory.CreateDirectory(Screens.Directory);
    await page.EvaluateAsync("""
      h => {
        const k = document.createElement('div');
        k.id = 'test-keyboard';
        k.textContent = 'keyboard';
        k.style.cssText = `position:fixed;left:0;right:0;bottom:0;height:${h}px;background:rgba(120,120,128,.92);color:#fff;
          font:600 18px system-ui;display:flex;align-items:center;justify-content:center;z-index:9999;pointer-events:none`;
        document.body.append(k);
      }
      """, height - above);
    await page.ScreenshotAsync(new() { Path = Path.Combine(Screens.Directory, $"{step}.png"), Animations = ScreenshotAnimations.Disabled });
    await page.EvaluateAsync("document.getElementById('test-keyboard').remove()");
    if (!resized)
      return;

    await page.SetViewportSizeAsync(width, above);
    await page.EvaluateAsync("() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))");
    foreach (var selector in selectors)
      await Assertions.Expect(page.Locator(selector)).ToBeInViewportAsync(new() { Ratio = 1 });
    (await page.EvaluateAsync<int>("document.documentElement.scrollHeight")).Should()
      .BeLessThanOrEqualTo(above, $"the page left above the keyboard does not scroll at {width}x{above}");
    await page.SetViewportSizeAsync(width, height);
  }
}
