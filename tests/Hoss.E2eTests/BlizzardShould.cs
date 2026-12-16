using Hoss.Ui.Theme;

namespace Hoss.E2eTests;

/// <summary>
/// The blizzard (owner's request): a shake of the phone (on a desktop, a few quick sweeps of the mouse) thickens the
/// season's snow into a blizzard, slanted with the tilt, that builds in, holds while the shaking goes on, then calms.
/// The tilt only leans the snow. The first tests drive the sweep rules (the pointer's readings, -1..1).
/// The rules are wwwroot/hoss-blizzard.js, pure (readings and times in, a strength out), driven here in a real browser
/// with made-up times; then the landing page in season with a shaken phone.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class BlizzardShould(HossAppFixture app)
{
  /// <summary>
  /// The module and a helper: <c>swing(sky, from, to, start, ms)</c> sends readings every 16 ms from one tilt to
  /// another, and returns the time it ends.
  /// </summary>
  private const string Prelude = """
    const b = await import('/_content/Hoss.Ui/hoss-blizzard.js');
    const swing = (sky, from, to, start, ms) => {
      for (let t = 0; t <= ms; t += 16) b.read(sky, from + (to - from) * t / ms, start + t);
      return start + ms;
    };
    // Brisk tilts, left and right in turn, each 200 ms, from `start`; returns the time the last one ends.
    const shake = (sky, count, start) => {
      let at = start;
      for (let i = 0; i < count; i++) at = swing(sky, i % 2 ? 0.4 : -0.4, i % 2 ? -0.4 : 0.4, at, 200);
      return at;
    };
    """;

  private async Task<T> RunAsync<T>(string body)
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/privacy");
    return await page.EvaluateAsync<T>($"async () => {{ {Prelude} {body} }}");
  }

  [Fact]
  public async Task StartAfterThreeBriskTiltsInARow()
  {
    var strength = await RunAsync<double[]>("""
      const two = b.create();
      const twoEnd = shake(two, 2, 0);
      const three = b.create();
      const threeEnd = shake(three, 3, 0);
      return [b.intensity(two, twoEnd + 1500), b.intensity(three, threeEnd + 1500)];
      """);

    strength[0].Should().Be(0, "two brisk tilts are not yet a blizzard");
    strength[1].Should().BeApproximately(0.8, 0.001, "the third one starts it, thick from the start");
  }

  [Fact]
  public async Task TakeNoNoticeOfSlowTilting()
  {
    var strength = await RunAsync<double>("""
      const sky = b.create();
      let at = 0;
      for (let i = 0; i < 6; i++) at = swing(sky, i % 2 ? 0.8 : -0.8, i % 2 ? -0.8 : 0.8, at, 2000);
      return b.intensity(sky, at);
      """);

    strength.Should().Be(0, "tilting the phone slowly, however far, only leans the snow");
  }

  [Fact]
  public async Task NeedTheBriskTiltsWithinFourSeconds()
  {
    var strength = await RunAsync<double>("""
      const sky = b.create();
      let at = shake(sky, 2, 0);
      at += 4500;   // a pause, held still
      b.read(sky, -0.4, at);
      at = shake(sky, 1, at);
      return b.intensity(sky, at + 1500);
      """);

    strength.Should().Be(0, "the first two are too long ago");
  }

  [Fact]
  public async Task BuildInHoldThenCalmBack()
  {
    var strength = await RunAsync<double[]>("""
      const sky = b.create();
      shake(sky, 3, 0);
      const start = sky.start;   // the moment the third brisk tilt lands
      return [0, 500, 1000, 5000, 6500, 8000, 9000].map(t => b.intensity(sky, start + t));
      """);

    strength.Should().BeEquivalentTo(new[] { 0, 0.4, 0.8, 0.8, 0.4, 0, 0 }, o => o.WithStrictOrdering()
      .Using<double>(c => c.Subject.Should().BeApproximately(c.Expectation, 0.01)).WhenTypeIs<double>(),
      "it builds in over a second, holds five, and calms over three");
  }

  [Fact]
  public async Task ThickenAndLastLongerWithMoreTiltingUpToACap()
  {
    var strength = await RunAsync<double[]>("""
      const sky = b.create();
      const levels = [];
      let at = shake(sky, 3, 0);
      at += 1000;
      b.read(sky, 0.4, at);
      for (let i = 0; i < 5; i++) {
        at = shake(sky, 1, at) + 1000;
        b.read(sky, i % 2 ? 0.4 : -0.4, at);
        levels.push(b.intensity(sky, at));
      }
      levels.push(b.intensity(sky, at + 3900));   // still blowing: the last tilt keeps it going
      return levels;
      """);

    strength.Should().BeEquivalentTo(new[] { 0.9, 1, 1, 1, 1, 1 }, o => o.WithStrictOrdering()
      .Using<double>(c => c.Subject.Should().BeApproximately(c.Expectation, 0.01)).WhenTypeIs<double>(),
      "each further brisk tilt thickens it a little, never past the cap");
  }

  // The traces (BlizzardTraces.js): an iPhone's motion while it is shaken on purpose or handled as usual (owner's
  // decision: on a phone the shake starts the blizzard, the tilt only leans the snow). A shake, or a few flicks of the
  // wrist, must start it within 2 s; everyday handling never.
  [Theory]
  [InlineData("a quick shake of the wrist, ±7° across, 3 a second")]
  [InlineData("a big shake of the wrist, ±12° across, 3 a second")]
  [InlineData("a shake forward and back, ±10°, 3 a second")]
  [InlineData("a jiggle side to side, ±3 cm, 3 a second (the hand moves, the phone hardly turns)")]
  [InlineData("three brisk tilts to the right and back, 20° in a quarter second, from a phone already leaning 20°")]
  [InlineData("three brisk tilts forward and back, 20° in a quarter second")]
  public async Task StartWithinTwoSecondsOfAShake(string trace)
  {
    var after = await PlayTraceAsync(trace);

    after.Should().BeInRange(0, 2000, "a person shaking the phone on purpose sees the blizzard start");
  }

  [Theory]
  [InlineData("reading the screen for ten seconds")]
  [InlineData("walking while reading, two steps a second")]
  [InlineData("picking the phone up from the table to read it")]
  [InlineData("putting the phone down on the table (a knock as it lands)")]
  [InlineData("turning round to look behind, and back")]
  [InlineData("tilting slowly all the way over and back, again and again")]
  public async Task StayCalmThroughEverydayHandling(string trace)
  {
    var after = await PlayTraceAsync(trace);

    after.Should().Be(-1, "holding, carrying and putting the phone down never blows up a blizzard");
  }

  /// <summary>
  /// Plays a trace's motion into the module as the page does and returns how long after the trace's <c>from</c> the
  /// blizzard started, or -1.
  /// </summary>
  private async Task<double> PlayTraceAsync(string name)
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/privacy");
    await page.AddScriptTagAsync(new() { Path = Path.Combine(AppContext.BaseDirectory, "BlizzardTraces.js") });
    return await page.EvaluateAsync<double>("""
      async name => {
        const b = await import('/_content/Hoss.Ui/hoss-blizzard.js');
        const trace = blizzardTraces().find(t => t.name === name);
        if (!trace) throw new Error(`no trace named ${name}`);
        const sky = b.create();
        for (const e of trace.samples) {
          b.motion(sky, e, e.t);
          if (b.intensity(sky, e.t) > 0) return e.t - (trace.from ?? 0);
        }
        return -1;
      }
      """, name);
  }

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
          const a = t < 1500 ? 11 * Math.sin(2 * Math.PI * 3 * t / 1000) : 0;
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
  /// Shakes the phone: a flick of the wrist left and right in turn, 3 a second, for a second and a half, then held
  /// still. The page hears the tilt and the motion, as on an iPhone.
  /// </summary>
  private static Task ShakeAsync(IPage page) => page.EvaluateAsync("""
    () => {
      let t = 0;
      window.__shake = setInterval(() => {
        t += 16;
        const w = 2 * Math.PI * 3, on = t < 1500 ? 1 : 0;
        const gamma = on * 10 * Math.sin(w * t / 1000);
        dispatchEvent(new DeviceOrientationEvent('deviceorientation', { alpha: 0, beta: 45, gamma }));
        dispatchEvent(new DeviceMotionEvent('devicemotion', {
          acceleration: { x: -on * 12 * Math.sin(w * t / 1000), y: 0, z: 0 },
          rotationRate: { alpha: 0, beta: 0, gamma: on * 10 * w * Math.cos(w * t / 1000) }, interval: 16,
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
