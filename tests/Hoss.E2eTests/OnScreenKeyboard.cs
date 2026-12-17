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
    // A field that moves (the landing's code field slides up under the sign) is measured where it settles, not mid-way.
    await page.EvaluateAsync("""
      () => Promise.all(document.getAnimations()
        .filter(a => a.effect?.getComputedTiming().iterations !== Infinity)
        .map(a => a.finished.catch(() => {})))
      """);
    foreach (var selector in selectors)
    {
      var box = (await page.Locator(selector).BoundingBoxAsync())!;
      box.Y.Should().BeGreaterThanOrEqualTo(0, $"{selector} is on screen at {width}x{height}");
      (box.Y + box.Height).Should().BeLessThanOrEqualTo(above, $"{selector} sits above an iPhone's keyboard at {width}x{height}");
    }

    await ShowAsync(page, above, step);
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

  /// <summary>Saves the frame <paramref name="step"/> with a grey band where the keyboard covers the page.</summary>
  public static async Task ShowAsync(IPage page, int above, string step)
  {
    var height = page.ViewportSize!.Height;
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
  }

  /// <summary>
  /// What iOS does as a field takes the focus, which Chromium never does: the keyboard rises over the page and Safari (or
  /// the app's web view) pans the page up by as much as the keyboard's height, so the field it focused sits just above
  /// the keyboard, whatever the page does next. Stood in for here by a band the page may scroll into (the keyboard's
  /// height, <c>#test-ios-pan</c>, gone with the focus) and a scroll at the moment of the focus. The visible area is then
  /// the top <paramref name="above"/> pixels of the viewport.
  /// </summary>
  public static Task PanLikeIosAsync(IBrowserContext context, int height, int above) =>
    context.AddInitScriptAsync($$"""
      document.addEventListener('focusin', e => {
        if (!(e.target instanceof HTMLInputElement)) return;
        if (!document.getElementById('test-ios-pan')) {
          const pan = document.createElement('div');
          pan.id = 'test-ios-pan';
          pan.style.cssText = 'height:{{height - above}}px;pointer-events:none';
          document.body.append(pan);
        }
        const bottom = e.target.getBoundingClientRect().bottom;
        if (bottom > {{above}}) window.scrollTo(0, window.scrollY + bottom - {{above}} + 12);
      }, true);
      document.addEventListener('focusout', () => document.getElementById('test-ios-pan')?.remove(), true);
      """);

  /// <summary>The height of the band <see cref="PanLikeIosAsync"/> lets the page scroll into (0 without the focus).</summary>
  public const string PanHeight = "document.getElementById('test-ios-pan')?.offsetHeight ?? 0";

  /// <summary>
  /// Every one of <paramref name="selectors"/> comes to lie whole in the top <paramref name="above"/> pixels of the
  /// viewport (what is in sight over the keyboard) and stays there, its motion done.
  /// </summary>
  public static async Task AssertInSightAsync(IPage page, int above, string where, params string[] selectors)
  {
    const string InSight = """
      ([above, selectors]) => !document.querySelector('[data-code-motion]') && selectors.every(s => {
        const r = document.querySelector(s)?.getBoundingClientRect();
        return r && r.top >= 0 && r.bottom <= above;
      })
      """;
    try
    {
      await page.WaitForFunctionAsync(InSight, new object[] { above, selectors }, new() { Timeout = 5000 });
    }
    catch (TimeoutException)
    {
      foreach (var selector in selectors)
      {
        var box = (await page.Locator(selector).BoundingBoxAsync())!;
        box.Y.Should().BeGreaterThanOrEqualTo(0, $"{selector} is in sight, not scrolled off the top, at {where}");
        (box.Y + box.Height).Should().BeLessThanOrEqualTo(above, $"{selector} is in sight above the keyboard, not under it, at {where}");
      }
      throw;
    }
  }
}
