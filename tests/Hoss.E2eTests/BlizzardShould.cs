using Hoss.Ui.Theme;

namespace Hoss.E2eTests;

/// <summary>
/// The blizzard (owner's request) on the landing page in season, in a real browser: a shake of the phone (on a desktop,
/// a few quick sweeps of the mouse) thickens the season's snow into a blizzard, slanted with the tilt, that builds in,
/// holds while the shaking goes on, then calms; the tilt only leans the snow. When and how strong (wwwroot/hoss-blizzard.js,
/// pure) and how the page follows the tilt (hoss-snow.js) are pinned without a browser, with made-up iPhone readings, by
/// tests/Hoss.JsTests (blizzard.test.mjs, snow.test.mjs); these check the real page's events, layers and CSS.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class BlizzardShould(HossAppFixture app)
{
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task BlowOnTheLandingPageWhenThePhoneIsShaken(string theme)
  {
    using var season = app.InSeason(Season.Christmas);
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true, IsMobile = true,
    });
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    var snowfall = page.Locator("[data-testid=snowfall]");
    await Assertions.Expect(snowfall).ToHaveAttributeAsync("data-tilt", "on");
    await Assertions.Expect(snowfall).ToHaveAttributeAsync("data-blizzard", "off");
    (await page.Locator("[data-testid=snowfall] [data-depth=storm] svg.flake").CountAsync()).Should().BeInRange(28, 40,
      "a fixed number of extra flakes, shown only in a blizzard");
    (await Veil(page)).Should().Be(0, "no haze while it is calm");

    await ShakeAsync(page);

    await Assertions.Expect(snowfall).ToHaveAttributeAsync("data-blizzard", "on");
    await page.WaitForFunctionAsync("() => +getComputedStyle(document.querySelector('[data-testid=snowfall]')).getPropertyValue('--storm') > 0.75");
    (await page.Locator("[data-testid=snowfall] [data-depth=storm] svg.flake").First
      .EvaluateAsync<double>("e => +getComputedStyle(e).opacity")).Should().BePositive("the extra flakes show");
    (await page.Locator("[data-testid=snowfall] [data-depth=near] svg.flake").First
      .EvaluateAsync<double>("e => e.getAnimations()[0].playbackRate")).Should().BeGreaterThan(2.5, "and the snow falls much faster");
    (await page.Locator("[data-testid=snowfall] [data-depth=gust] svg.flake").First
      .EvaluateAsync<double>("e => +getComputedStyle(e).opacity")).Should().BePositive("big near flakes blow past");
    (await Veil(page)).Should().BeInRange(0.12, 0.35, "a light haze behind the page, never over it");
    await ChristmasShould.AssertDecorationsCoverNothingAsync(page, "the landing page in a blizzard");

    await page.EvaluateAsync("() => clearInterval(window.__shake)");
    await Assertions.Expect(snowfall).ToHaveAttributeAsync("data-blizzard", "off", new() { Timeout = 15000 });
  }

  [Fact]
  public async Task BlowOnTheLandingPageWhenThePhoneIsJiggled()
  {
    using var season = app.InSeason(Season.Christmas);
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true, IsMobile = true,
    });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    var snowfall = page.Locator("[data-testid=snowfall]");
    await Assertions.Expect(snowfall).ToHaveAttributeAsync("data-tilt", "on");

    // Moved side to side, hardly turned: the tilt stays level, only the motion tells.
    await page.EvaluateAsync("""
      () => {
        let t = 0;
        const timer = setInterval(() => {
          t += 16;
          const a = t < 1500 ? 18 * Math.sin(2 * Math.PI * 3.5 * t / 1000) : 0;
          dispatchEvent(new DeviceMotionEvent('devicemotion', {
            acceleration: { x: a, y: 0, z: 0 }, rotationRate: { alpha: 0, beta: 0, gamma: 0 }, interval: 16,
          }));
          dispatchEvent(new DeviceOrientationEvent('deviceorientation', { alpha: 0, beta: 40, gamma: 0 }));
          if (t >= 1500) clearInterval(timer);
        }, 16);
      }
      """);

    await Assertions.Expect(snowfall).ToHaveAttributeAsync("data-blizzard", "on");
  }

  [Fact]
  public async Task BlowOnADesktopWhenTheMouseSweepsQuickly()
  {
    using var season = app.InSeason(Season.Christmas);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = 1280, Height = 800 } });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    var snowfall = page.Locator("[data-testid=snowfall]");
    await Assertions.Expect(snowfall).ToHaveAttributeAsync("data-tilt", "on");

    for (var i = 0; i < 4; i++)
      await page.Mouse.MoveAsync(i % 2 == 0 ? 1200 : 80, 600, new() { Steps = 6 });

    await Assertions.Expect(snowfall).ToHaveAttributeAsync("data-blizzard", "on");
  }

  /// <summary>How strong the blizzard's haze is drawn now (its opacity).</summary>
  private static Task<double> Veil(IPage page) =>
    page.Locator("[data-testid=snowfall] > .veil").EvaluateAsync<double>("e => +getComputedStyle(e).opacity");

  /// <summary>
  /// Shakes the phone firmly: a flick of the wrist left and right in turn, ±14°, 3 a second, for a second and a half, then held
  /// still. The page hears the tilt and the motion, as on an iPhone.
  /// </summary>
  private static Task ShakeAsync(IPage page) => page.EvaluateAsync("""
    () => {
      let t = 0;
      window.__shake = setInterval(() => {
        t += 16;
        const w = 2 * Math.PI * 3, on = t < 1500 ? 1 : 0;
        const gamma = on * 14 * Math.sin(w * t / 1000);
        dispatchEvent(new DeviceOrientationEvent('deviceorientation', { alpha: 0, beta: 45, gamma }));
        dispatchEvent(new DeviceMotionEvent('devicemotion', {
          acceleration: { x: -on * 16 * Math.sin(w * t / 1000), y: 0, z: 0 },
          rotationRate: { alpha: 0, beta: 0, gamma: on * 14 * w * Math.cos(w * t / 1000) }, interval: 16,
        }));
        if (!on) clearInterval(window.__shake);
      }, 16);
    }
    """);

  [Fact]
  public async Task OnlyLeanTheSnowWhenThePhoneIsTilted()
  {
    using var season = app.InSeason(Season.Christmas);
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true, IsMobile = true,
    });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    var snowfall = page.Locator("[data-testid=snowfall]");
    await Assertions.Expect(snowfall).ToHaveAttributeAsync("data-tilt", "on");
    var near = page.Locator("[data-testid=snowfall] [data-depth=near]").First;
    var still = await near.EvaluateAsync<string>("e => e.style.transform");

    // Brisk tilts left and right, 30° in a fifth of a second, eight times (the trigger before the owner's decision),
    // with a level, quiet motion: the phone turns, nothing shakes it.
    await page.EvaluateAsync("""
      () => new Promise(done => {
        let t = 0;
        const timer = setInterval(() => {
          t += 16;
          const phase = Math.floor(t / 200);
          const gamma = phase < 8 ? (phase % 2 ? 1 - (t % 200) / 100 : -1 + (t % 200) / 100) * 15 : 15;
          dispatchEvent(new DeviceOrientationEvent('deviceorientation', { alpha: 0, beta: 45, gamma }));
          if (phase >= 9) { clearInterval(timer); requestAnimationFrame(() => requestAnimationFrame(done)); }
        }, 16);
      })
      """);

    (await near.EvaluateAsync<string>("e => e.style.transform")).Should().NotBe(still, "the tilt still leans the snow");
    (await snowfall.GetAttributeAsync("data-blizzard")).Should().Be("off", "on a phone only a shake starts the blizzard");
  }
}
