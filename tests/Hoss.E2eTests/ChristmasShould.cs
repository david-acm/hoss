using System.Net.Http.Json;
using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.JoinGame;
using Hoss.Ui.Theme;
using static Hoss.E2eTests.SummaryShould;

namespace Hoss.E2eTests;

/// <summary>
/// The Christmas layer in a real browser, forced on through the host's season calendar: the dressed-up logo, the
/// snowfall and the three wise men on the landing page, the snowfall in the lobby; at the table ("Deck the Table") the
/// garland along the felt's top edge, snow falling inside the felt, Santa hats on the seats, the gift-wrapped card backs
/// and the felt's corner ornament (bidding and trick play); the holly or star and the nativity on the hand summary; the
/// MERRY CHRISTMAS ribbon with its small cross and the snowflakes by the winner's crown. In both themes, at the three
/// supported sizes and an iPhone's visible area. Every frame fits without scrolling, the logo keeps clear of the
/// feedback button, and no decoration sits over anything a player taps or reads.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class ChristmasShould(HossAppFixture app)
{
  /// <summary>The three supported sizes and an iPhone 15 in Safari (its visible area).</summary>
  private static readonly (string Name, int Width, int Height)[] Sizes = [.. Screens.Viewports, ("iphone", 393, 659)];

  /// <summary>
  /// Tablets held upright (iPad mini, iPad Pro 13): the screens around the table are the phone's, zoomed
  /// (<c>--hoss-screen-zoom</c>), and their decorations with them. The table itself is checked at <see cref="Sizes"/>.
  /// </summary>
  private static readonly (string Name, int Width, int Height)[] Tablets = [("ipad-mini", 744, 1133), ("ipad-pro-13", 1032, 1376)];

  /// <summary>An iPhone 15/16 Pro drawn edge to edge, the Dynamic Island band on top and the home indicator below.</summary>
  private static readonly (string Name, int Width, int Height)[] Island = [("iphone-island", 393, 852)];

  /// <summary>
  /// A frame at each of <see cref="Sizes"/>, then one on the edge-to-edge iPhone, where nothing a player taps or reads
  /// may sit in the island's or the home indicator's band (the snow, being decoration, may).
  /// </summary>
  private async Task CaptureAsync(string step, string path, Func<IPage, Task> prepare, string theme, string? seatOf = null, bool touch = true)
  {
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, step, path, prepare, Sizes, theme, seatOf: seatOf, touch: touch);
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, step, path, async page =>
    {
      await prepare(page);
      await Screens.AssertClearOfSafeAreaAsync(page, Screens.SafeArea.DynamicIsland, step);
    }, Island, theme, seatOf: seatOf, touch: touch, safeArea: Screens.SafeArea.DynamicIsland);
  }

  [Theory]
  [InlineData("wood", "folk")]
  [InlineData("neon", "arcade")]
  public async Task DressTheLandingPageWithoutScrolling(string theme, string style)
  {
    using var season = app.InSeason(Season.Christmas);

    async Task Dressed(IPage page)
    {
      var logo = page.Locator("h1 [data-testid=logo]");
      await Assertions.Expect(logo.Locator("[data-testid=logo-season]")).ToHaveAttributeAsync("data-style", style);
      await Assertions.Expect(logo).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await AssertSnowStaysBehindAsync(page);
      await AssertSnowHasVolumeAsync(page);
      await AssertSnowCapsLieOnTheButtonsAsync(page, "play-friends", "play-bots");
      await AssertWiseMenStayBehindAsync(page, style);
      await AssertDecorationsCoverNothingAsync(page, "the landing page");
      await AssertTheLandingCrossStandsClearAsync(page, style);

      var plaque = (await logo.BoundingBoxAsync())!;
      var corner = (await page.Locator("[data-testid=corner-bar]").BoundingBoxAsync())!;
      var overlaps = plaque.X < corner.X + corner.Width && corner.X < plaque.X + plaque.Width
                  && plaque.Y < corner.Y + corner.Height && corner.Y < plaque.Y + plaque.Height;
      overlaps.Should().BeFalse("the corner bar (sound, settings, feedback) keeps the top-right corner to itself");
    }

    await CaptureAsync($"40-christmas-landing-{theme}", "/", Dressed, theme, touch: false);
    // The small phone too (an iPhone SE in Safari): the bigger procession adds no scroll there either.
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"40-christmas-landing-{theme}", "/", Dressed,
      Screens.Phones.Where(p => p.Name == "se-safari"), theme, touch: false);
    // And the tablets held upright, where the page is zoomed.
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"40-christmas-landing-{theme}", "/", Dressed, Tablets, theme, touch: false);
  }

  [Fact]
  public async Task LeaveTheLandingPagePlainOutOfSeason()
  {
    using var season = app.InSeason(Season.None);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");

    await Assertions.Expect(page.Locator("h1 [data-testid=logo]")).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator("[data-testid=logo-season]")).ToHaveCountAsync(0);
    await Assertions.Expect(page.Locator("[data-testid=snowfall]")).ToHaveCountAsync(0);
    await Assertions.Expect(page.Locator("[data-testid=wise-men]")).ToHaveCountAsync(0);
    await Assertions.Expect(page.Locator("[data-testid=landing-cross]")).ToHaveCountAsync(0);
  }

  /// <summary>
  /// The owner: the wise men were too visible walking behind the text at the page's foot. They ride on empty ground
  /// instead, in two alternating passes, high just below the logo and low by their star (the owner's second ask): the
  /// bands they cross (the full width, as they walk the whole page) meet no text, link, tile, button or field (the high
  /// one only the plaque it passes behind), and their star meets none either, at every landing size (the iPhone app's edge-to-edge screen too), in both
  /// themes, with the page's longest column (LEARN TO PLAY and Records on) as well as the default one.
  /// </summary>
  [Theory]
  [InlineData("wood", false)]
  [InlineData("neon", false)]
  [InlineData("wood", true)]
  [InlineData("neon", true)]
  public async Task WalkTheWiseMenOverEmptyGround(string theme, bool everyLink)
  {
    using var season = app.InSeason(Season.Christmas);
    using var flags = everyLink ? app.WithFlags(HossFeatures.LearnMode, HossFeatures.Records) : null;
    var step = $"41-christmas-wise-men-{theme}{(everyLink ? "-links" : "")}";
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, step, "/", AssertTheWiseMenCrossEmptyGroundAsync,
      [.. Screens.Viewports, .. Screens.Phones, .. Tablets], theme, touch: false);
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, step, "/", AssertTheWiseMenCrossEmptyGroundAsync,
      Island, theme, touch: false, safeArea: Screens.SafeArea.DynamicIsland);
  }

  /// <summary>
  /// With a game to go back to, its slim strip sits under the full-size sign and the column is longer: the wise men
  /// still cross only empty ground, the high pass beside the sign, clear of the strip (a screen 700px tall or more
  /// always has it). Where the column comes down to the low band (1280×800, and a phone with Records on) both passes
  /// walk high (the owner), the star and its cross clear of everything too; a large desktop keeps both passes. On a
  /// short phone (650px tall or less), where the column fills the screen down to its foot, they stay out rather than
  /// walk behind it.
  /// </summary>
  [Theory]
  [InlineData("wood", false)]
  [InlineData("neon", false)]
  [InlineData("wood", true)]
  [InlineData("neon", true)]
  public async Task KeepTheWiseMenOffTheWayBackToAGame(string theme, bool everyLink)
  {
    using var season = app.InSeason(Season.Christmas);
    using var flags = everyLink ? app.WithFlags(HossFeatures.LearnMode, HossFeatures.Records) : null;
    using var api = app.Api();
    var code = await CreateGameAsync(api);
    var alice = (await ReadAsync<JoinGameResponse>(await api.PostAsJsonAsync($"/api/games/{code}/players", new { name = "Alice", team = "NorthSouth" }))).PlayerId;

    async Task Resuming(IPage page)
    {
      await Assertions.Expect(page.Locator("[data-testid=resume-strip]")).ToBeVisibleAsync();
      if (page.ViewportSize!.Width < 720 && page.ViewportSize.Height <= 650)
        await Assertions.Expect(page.Locator("[data-testid=wise-men]")).ToBeHiddenAsync();
      else
        await AssertTheWiseMenCrossEmptyGroundAsync(page, passes: page.ViewportSize switch
        {
          { Width: 1280, Height: 800 } => Passes.HighOnly,
          { Width: 390, Height: 844 } when everyLink => Passes.HighOnly,
          { Width: 1920 } => Passes.Both,
          { Height: >= 700 } => Passes.WithHigh,
          _ => Passes.MayStayOut,
        });
    }

    var step = $"41-christmas-wise-men-resume-{theme}{(everyLink ? "-links" : "")}";
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, step, "/", Resuming, [.. Screens.Viewports, .. Screens.Phones, .. Tablets], theme,
      seatOf: $"/games/{code}/play?playerId={alice}", touch: false);
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, step, "/", Resuming, Island, theme,
      seatOf: $"/games/{code}/play?playerId={alice}", touch: false, safeArea: Screens.SafeArea.DynamicIsland);
  }

  /// <summary>The things on the landing page a player reads or taps, which the wise men's bands keep clear of.</summary>
  private const string LandingContent =
    "h1, h2, p, a, button, input, label, section, .tile, .tagline, .fan, .foot, .mud-input-control, [data-testid=corner-bar]";

  /// <summary>
  /// Where the procession is at a share of its walk (the ride paused there): the riders' band, top of the highest king
  /// to the bottom of the lowest. The walk alternates two passes (the owner): a high one just below the logo, then a
  /// low one by the star, so <c>.27</c> is the middle of the high pass and <c>.8</c> of the low one.
  /// </summary>
  private const string RidersAt = """
    f => {
      const root = document.querySelector('[data-testid=wise-men]');
      const walk = [root.querySelector('.lane'), root.querySelector('.procession')].flatMap(e => e.getAnimations());
      for (const a of walk) {
        a.pause();
        a.currentTime = a.effect.getComputedTiming().duration * (f + 1) + a.effect.getTiming().delay;
      }
      const kings = [...root.querySelectorAll('svg.king')].map(k => k.getBoundingClientRect());
      return [Math.min(...kings.map(k => k.top)), Math.max(...kings.map(k => k.bottom))];
    }
    """;

  /// <summary>
  /// Which passes a screen must have: both, both high (no ground for the low band), at least the high one, any, or
  /// any or none at all (no ground anywhere: they stay out).
  /// </summary>
  private enum Passes { Both, HighOnly, WithHigh, Any, MayStayOut }

  /// <summary>
  /// Both passes cross empty ground. The low pass (its riders' full-width band) and the star's own box meet nothing of
  /// <see cref="LandingContent"/>. The high pass rides with its feet just below the logo (between the plaque's foot and
  /// whatever follows it), above the low one, and meets nothing either but the plaque itself, which it walks behind;
  /// where that would put the riders behind the corner bar (a short phone, its small sign beside the bar) there is no
  /// ground up there and both passes keep to the low band; where the page's column comes down to the low band instead,
  /// both walk the high pass, and the star and its cross stand clear of everything too, the cross under the star. A
  /// screen 700px tall or more always has the high pass.
  /// </summary>
  private static Task AssertTheWiseMenCrossEmptyGroundAsync(IPage page) =>
    AssertTheWiseMenCrossEmptyGroundAsync(page, page.ViewportSize!.Height >= 700 ? Passes.Both : Passes.Any);

  /// <inheritdoc cref="AssertTheWiseMenCrossEmptyGroundAsync(IPage)"/>
  /// <param name="passes">Which passes this screen must have.</param>
  private static async Task AssertTheWiseMenCrossEmptyGroundAsync(IPage page, Passes passes)
  {
    await Assertions.Expect(page.Locator("[data-testid=wise-men] svg.king")).ToHaveCountAsync(3);
    await page.EvaluateAsync("document.fonts.ready");
    // Placed once the page's column has settled (the theme, the fonts): a tall screen always gets its high pass.
    var placed = passes switch
    {
      Passes.Both => "[data-passes='2']",
      Passes.HighOnly => "[data-passes='high']",
      Passes.WithHigh => ":is([data-passes='2'], [data-passes='high'])",
      Passes.Any => "[data-passes]:not([data-passes='none'])",
      _ => "[data-passes]",
    };
    await Assertions.Expect(page.Locator($"[data-testid=wise-men]{placed}")).ToHaveCountAsync(1);
    await page.EvaluateAsync("() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))");
    var size = $"{page.ViewportSize!.Width}x{page.ViewportSize.Height}";
    var mode = await page.Locator("[data-testid=wise-men]").GetAttributeAsync("data-passes");
    if (mode == "none")
    {
      // No ground anywhere: out of sight, the star and the riders.
      await Assertions.Expect(page.Locator("[data-testid=wise-men]")).ToBeHiddenAsync();
      return;
    }

    var high = await page.EvaluateAsync<double[]>(RidersAt, .27);
    var low = await page.EvaluateAsync<double[]>(RidersAt, .8);

    var logo = (await page.Locator("h1:has([data-testid=logo])").BoundingBoxAsync())!;
    switch (mode)
    {
      case "2":
        (high[1] < low[0]).Should().BeTrue($"the kings take a high pass below the logo and a low one by the star at {size} (high {high[0]:0}-{high[1]:0}, low {low[0]:0}-{low[1]:0})");
        break;
      case "high":
        low.Should().Equal(high, $"without ground down there both passes walk high at {size}");
        break;
      default:
        high.Should().Equal(low, $"without ground up there both passes keep to the low band at {size}");
        break;
    }

    if (mode is "2" or "high")
    {
      high[1].Should().BeInRange(logo.Y + logo.Height, logo.Y + logo.Height + 24, $"the high pass rides just below the logo at {size}");
      (await HitsAsync(page, high, star: false, except: "h1")).Should().BeEmpty($"the high pass crosses empty ground at {size}");
    }

    if (mode == "high")
    {
      // Where nothing animates (a screenshot with animations off) they stand on the high pass too, not the low band.
      var still = await page.EvaluateAsync<double[]>("""
        () => {
          const root = document.querySelector('[data-testid=wise-men]');
          root.querySelector('.lane').getAnimations().forEach(a => a.cancel());
          const kings = [...root.querySelectorAll('svg.king')].map(k => k.getBoundingClientRect());
          return [Math.min(...kings.map(k => k.top)), Math.max(...kings.map(k => k.bottom))];
        }
        """);
      still[1].Should().BeApproximately(high[1], 1, $"standing still, they stand on the high pass at {size}");
      (await HitsAsync(page, null, star: true)).Should().BeEmpty($"the star and its cross stand on empty ground at {size}");
      var cross = page.Locator("[data-testid=landing-cross]");
      if (await cross.IsVisibleAsync())
        await AssertTheCrossStandsUnderTheStarAsync(page);
    }
    else
      (await HitsAsync(page, low, star: true)).Should().BeEmpty($"the low pass and the star cross empty ground at {size}");
  }

  /// <summary>
  /// What of <see cref="LandingContent"/> (less <paramref name="except"/>, which the riders may pass behind) meets the
  /// riders' band <paramref name="band"/> (if any) across the whole width, and with <paramref name="star"/> the star's box
  /// and its cross's too.
  /// </summary>
  private static Task<string[]> HitsAsync(IPage page, double[]? band, bool star, string? except = null) =>
    page.EvaluateAsync<string[]>("""
      ([content, band, withStar, except]) => {
        const [top, bottom] = band ?? [0, 0];
        const star = document.querySelector('[data-testid=wise-men] svg.guiding-star').getBoundingClientRect();
        const crossMark = document.querySelector('[data-testid=landing-cross]');
        const cross = crossMark && getComputedStyle(crossMark).display !== 'none' ? crossMark.getBoundingClientRect() : null;
        const box = r => `${Math.round(r.left)},${Math.round(r.top)} ${Math.round(r.width)}x${Math.round(r.height)}`;
        const out = [];
        for (const e of document.querySelectorAll(content)) {
          if (e.closest('[data-season]')) continue;   // a decoration's own parts
          if (except && e.matches(except)) continue;
          const r = e.getBoundingClientRect();
          if (r.width < 2 || r.height < 2 || getComputedStyle(e).visibility === 'hidden') continue;
          const name = e.dataset.testid ?? (e.tagName.toLowerCase() + '.' + e.className);
          if (band && r.top < bottom && top < r.bottom)
            out.push(`riders (y ${Math.round(top)}-${Math.round(bottom)}) behind ${name} at ${box(r)}`);
          if (withStar && r.left < star.right && star.left < r.right && r.top < star.bottom && star.top < r.bottom)
            out.push(`star (${box(star)}) behind ${name} at ${box(r)}`);
          if (withStar && cross && r.left < cross.right && cross.left < r.right && r.top < cross.bottom && cross.top < r.bottom)
            out.push(`cross (${box(cross)}) behind ${name} at ${box(r)}`);
        }
        return out;
      }
      """, new object?[] { LandingContent, band, star, except });

  /// <summary>Under reduced motion the procession stands still; while the page is hidden the walk pauses.</summary>
  [Fact]
  public async Task StillTheWiseMenUnderReducedMotionAndPauseThemWhileHidden()
  {
    using var season = app.InSeason(Season.Christmas);
    const string Running = "[...document.querySelectorAll('[data-testid=wise-men] *')].flatMap(e => e.getAnimations()).filter(a => a.playState === 'running').length";

    await using (var still = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl, ReducedMotion = ReducedMotion.Reduce, ViewportSize = new() { Width = 1280, Height = 800 },
    }))
    {
      var page = await still.NewPageAsync();
      await page.GotoAsync("/");
      await Assertions.Expect(page.Locator("[data-testid=wise-men] svg.king")).ToHaveCountAsync(3);
      (await page.EvaluateAsync<int>(Running)).Should().Be(0, "a still procession under reduced motion");
      await Assertions.Expect(page.Locator("[data-testid=wise-men][data-passes='2']")).ToHaveCountAsync(1);

      // Standing on the high pass's ground: feet just below the logo, beside it (left of the plaque), not behind it.
      var logo = (await page.Locator("h1:has([data-testid=logo])").BoundingBoxAsync())!;
      var riders = await page.EvaluateAsync<double[]>("""
        () => {
          const kings = [...document.querySelectorAll('[data-testid=wise-men] svg.king')].map(k => k.getBoundingClientRect());
          return [Math.max(...kings.map(k => k.right)), Math.max(...kings.map(k => k.bottom))];
        }
        """);
      riders[1].Should().BeInRange(logo.Y + logo.Height, logo.Y + logo.Height + 24, "they stand on the high pass, just below the logo");
      riders[0].Should().BeLessThanOrEqualTo(logo.X, "beside the plaque, not behind it");
    }

    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var walking = await context.NewPageAsync();
    await walking.GotoAsync("/");
    await Assertions.Expect(walking.Locator("[data-testid=wise-men] svg.king")).ToHaveCountAsync(3);
    (await walking.EvaluateAsync<int>(Running)).Should().BeGreaterThan(12, "they walk while the page is shown");

    await walking.EvaluateAsync("""
      () => {
        Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => 'hidden' });
        Object.defineProperty(document, 'hidden', { configurable: true, get: () => true });
        document.dispatchEvent(new Event('visibilitychange'));
      }
      """);
    (await walking.EvaluateAsync<int>(Running)).Should().Be(0, "nothing walks while the page is hidden");

    await walking.EvaluateAsync("""
      () => {
        Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => 'visible' });
        Object.defineProperty(document, 'hidden', { configurable: true, get: () => false });
        document.dispatchEvent(new Event('visibilitychange'));
      }
      """);
    (await walking.EvaluateAsync<int>(Running)).Should().BeGreaterThan(12, "and they walk on when it is shown again");
  }

  [Theory]
  [InlineData("wood", "folk")]
  [InlineData("neon", "arcade")]
  public async Task DressTheTableFromTheLobbyToTheWin(string theme, string style)
  {
    using var season = app.InSeason(Season.Christmas);
    using var api = app.Api();
    var code = await CreateGameAsync(api);
    var ids = new Dictionary<int, int>();   // seat → player id
    foreach (var (name, team) in new[] { ("Alice", "NorthSouth"), ("Bob", "EastWest"), ("Carol", "NorthSouth"), ("Dave", "EastWest") })
    {
      var joined = await ReadAsync<JoinGameResponse>(await api.PostAsJsonAsync($"/api/games/{code}/players", new { name, team }));
      ids[joined.Seat] = joined.PlayerId;
    }

    var alice = ids[0];
    async Task Lobby(IPage page)
    {
      await Assertions.Expect(page.Locator("[data-testid=lobby]")).ToBeVisibleAsync();
      await Assertions.Expect(page.Locator("[data-testid=snowfall]")).ToHaveAttributeAsync("data-style", style);
      await AssertSnowStaysBehindAsync(page);
      await Assertions.Expect(page.Locator("[data-testid=ready] [data-testid=snow-cap]")).ToHaveCountAsync(1);
      await AssertSnowCapsLieOnTheButtonsAsync(page, "ready");
      await AssertDecorationsCoverNothingAsync(page, "the lobby");
    }
    await CaptureAsync($"41-christmas-lobby-{theme}", $"/games/{code}?playerId={alice}", Lobby, theme, seatOf: $"/games/{code}/play?playerId={alice}");
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"41-christmas-lobby-{theme}", $"/games/{code}?playerId={alice}", Lobby, Tablets, theme,
      seatOf: $"/games/{code}/play?playerId={alice}");

    foreach (var id in ids.Values)
      (await api.PostAsync($"/api/games/{code}/players/{id}/ready", null)).EnsureSuccessStatusCode();
    var game = await GameAsync(api, code);
    await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids[game.Dealer!.Value] });

    // Bidding: the face-down cards around the felt are flecked with snow.
    var bidder = ids[(await GameAsync(api, code)).CurrentSeat!.Value];
    await CaptureAsync($"42-christmas-bidding-{theme}", $"/games/{code}/play?playerId={bidder}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=game]")).ToHaveAttributeAsync("data-stage", "Bidding");
      await AssertSnowyCardBacksAsync(page);
      await Assertions.Expect(page.Locator("[data-testid=table] [data-testid=felt-season]")).ToHaveAttributeAsync("data-style", style);
      await AssertTheTableIsDeckedAsync(page, style);
    }, theme);

    // Trick play: one bid of one, spades trump, the leader's card on the felt.
    await PlayUntilACardIsOnTheFeltAsync(api, code, ids);
    var next = ids[(await GameAsync(api, code)).CurrentSeat!.Value];
    await CaptureAsync($"43-christmas-trick-{theme}", $"/games/{code}/play?playerId={next}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=game]")).ToHaveAttributeAsync("data-stage", "Playing");
      await AssertSnowyCardBacksAsync(page);
      await Screens.AssertTrumpMarkClearAsync(page, "a card led in season");
      await AssertTheTableIsDeckedAsync(page, style);
    }, theme);

    // The hand summary: holly (wood) or a star (neon) in the banner's corner.
    await PlayHandAsync(api, code, ids);
    (await GameAsync(api, code)).Stage.Should().Be(GameStage.ReadyToDeal);
    async Task Summary(IPage page)
    {
      var sprig = page.Locator("[data-testid=hand-summary] [data-testid=summary-season]");
      await Assertions.Expect(sprig).ToHaveAttributeAsync("data-style", style);
      await Assertions.Expect(sprig).ToBeInViewportAsync(new() { Ratio = 1 });
      var nativity = page.Locator("[data-testid=hand-summary] [data-testid=summary-nativity]");
      await Assertions.Expect(nativity).ToHaveAttributeAsync("data-style", style);
      await Assertions.Expect(nativity).ToBeInViewportAsync(new() { Ratio = 1 });
      await AssertDecorationsCoverNothingAsync(page, "the hand summary");
    }
    await CaptureAsync($"44-christmas-summary-{theme}", $"/games/{code}/play?playerId={alice}", Summary, theme);
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"44-christmas-summary-{theme}", $"/games/{code}/play?playerId={alice}", Summary, Tablets, theme);

    // The win: a snowflake on each side of the crown.
    for (var hand = 2; (await GameAsync(api, code)).Stage != GameStage.Finished; hand++)
    {
      hand.Should().BeLessThan(60, "North-South bids one every hand, so they reach 31 long before this");
      await PlayHandAsync(api, code, ids);
    }

    async Task Won(IPage page)
    {
      await Assertions.Expect(page.Locator("[data-testid=won-headline]")).ToHaveTextAsync("WE WIN!");
      await Assertions.Expect(page.Locator("[data-testid=won-season]")).ToHaveAttributeAsync("data-style", style);
      var ribbon = page.Locator("[data-testid=won-ribbon]");
      await Assertions.Expect(ribbon).ToHaveAttributeAsync("data-style", style);
      await Assertions.Expect(ribbon).ToContainTextAsync("MERRY CHRISTMAS");
      await Assertions.Expect(ribbon).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=won-cross]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await AssertDecorationsCoverNothingAsync(page, "the win");
    }
    await CaptureAsync($"45-christmas-won-{theme}", $"/games/{code}/play?playerId={alice}", Won, theme);
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"45-christmas-won-{theme}", $"/games/{code}/play?playerId={alice}", Won, Tablets, theme);
  }

  /// <summary>The near layer's and the far layer's horizontal offset (px), as the page draws them now.</summary>
  private const string LayerShift = """
    () => ['near', 'far'].map(d => {
      const t = getComputedStyle(document.querySelector(`[data-testid=snowfall] > [data-depth=${d}]`)).transform;
      return t === 'none' ? 0 : new DOMMatrix(t).m41;
    })
    """;

  /// <summary>Keeps sending the phone's tilt (degrees left/right, gamma; held up at 45 degrees, beta) until told otherwise.</summary>
  private static Task TiltAsync(IPage page, double gamma) => page.EvaluateAsync("""
    g => {
      clearInterval(window.__tilt);
      const send = gamma => dispatchEvent(new DeviceOrientationEvent('deviceorientation', { alpha: 0, beta: 45, gamma }));
      send(0);   // how the phone is held at first is the middle
      window.__tilt = setInterval(() => send(g), 30);
    }
    """, gamma);

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task TiltTheSnowWithThePhone(string theme)
  {
    using var season = app.InSeason(Season.Christmas);
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true, IsMobile = true,
    });
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await Assertions.Expect(page.Locator("[data-testid=snowfall]")).ToHaveAttributeAsync("data-tilt", "on");

    await TiltAsync(page, 25);
    await page.WaitForFunctionAsync($"() => ({LayerShift})()[0] < -6");
    var right = await page.EvaluateAsync<double[]>(LayerShift);
    right[1].Should().BeNegative("the far snow moves the same way").And.BeGreaterThan(right[0] / 2, "but much less than the near snow");

    await TiltAsync(page, -25);
    await page.WaitForFunctionAsync($"() => ({LayerShift})()[0] > 6");
    var left = await page.EvaluateAsync<double[]>(LayerShift);
    left[1].Should().BePositive().And.BeLessThan(left[0] / 2);
    await AssertDecorationsCoverNothingAsync(page, "the tilted landing page");
  }

  /// <summary>
  /// The near layer's horizontal offset (px) at every frame for <c>ms</c>, after <c>skip</c> ms: its least and its most.
  /// </summary>
  private static Task<double[]> NearRangeAsync(IPage page, int skip, int ms) => page.EvaluateAsync<double[]>("""
    ([skip, ms]) => new Promise(done => {
      const near = () => {
        const t = getComputedStyle(document.querySelector('[data-testid=snowfall] > [data-depth=near]')).transform;
        return t === 'none' ? 0 : new DOMMatrix(t).m41;
      };
      let low = Infinity, high = -Infinity;
      const begin = performance.now();
      const look = now => {
        if (now - begin >= skip) { const x = near(); low = Math.min(low, x); high = Math.max(high, x); }
        if (now - begin < skip + ms) requestAnimationFrame(look); else done([low, high]);
      };
      requestAnimationFrame(look);
    })
    """, new[] { skip, ms });

  /// <summary>Opens the landing page in season on a phone, the snow following the tilt.</summary>
  private async Task<(IBrowserContext Context, IPage Page)> PhoneAsync()
  {
    var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true, IsMobile = true,
    });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await Assertions.Expect(page.Locator("[data-testid=snowfall]")).ToHaveAttributeAsync("data-tilt", "on");
    return (context, page);
  }

  // Calmer since TestFlight build 64 (owner: "too sensitive"): the near snow moves about half a pixel a degree for a small
  // tilt (it was one). Then (owner: "increase the parallax a bit, not the sensitivity") a real tilt carries it
  // further, up to about 30 px (it was 21; 32 before build 64), while a small tilt moves it about as little as before.
  [Fact]
  public async Task LeanTheSnowGentlyForASmallTilt()
  {
    using var season = app.InSeason(Season.Christmas);
    var (context, page) = await PhoneAsync();
    await using var _ = context;

    await TiltAsync(page, 10);
    var range = await NearRangeAsync(page, 0, 2000);

    (-range[0]).Should().BeInRange(4, 7, "a 10° tilt still moves the near snow only a few pixels");
  }

  [Fact]
  public async Task LeanTheSnowNoFurtherThanTheCap()
  {
    using var season = app.InSeason(Season.Christmas);
    var (context, page) = await PhoneAsync();
    await using var _ = context;

    await TiltAsync(page, 60);
    var range = await NearRangeAsync(page, 0, 2500);

    (-range[0]).Should().BeInRange(26, 31, "a phone tipped right over leans the near snow about 30 px, no further");
  }

  [Fact]
  public async Task HoldTheSnowSteadyInAHandThatSways()
  {
    using var season = app.InSeason(Season.Christmas);
    var (context, page) = await PhoneAsync();
    await using var _ = context;

    // Held to read: the hand sways ±1.5° twice a second.
    await page.EvaluateAsync("""
      () => {
        const begin = performance.now();
        const send = gamma => dispatchEvent(new DeviceOrientationEvent('deviceorientation', { alpha: 0, beta: 45, gamma }));
        send(0);
        window.__tilt = setInterval(() => send(1.5 * Math.sin(2 * Math.PI * 2 * (performance.now() - begin) / 1000)), 16);
      }
      """);
    var range = await NearRangeAsync(page, 1000, 2000);

    (range[1] - range[0]).Should().BeLessThan(0.5, "the flakes glide, they do not tremble with the hand, even with the longer lean");
  }

  /// <summary>
  /// The iOS app's page has its own launch ground (Hoss.Shell's wwwroot/app.css), shown before the theme paints. It must
  /// leave the snow and the wise men in view (#214): a background on <c>html</c> keeps the body's ground off the canvas,
  /// and the body then paints an opaque box over everything at z-index -1. The landing page, with that stylesheet added,
  /// must look different with the snow and the procession than without them.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task ShowTheSnowThroughTheAppsGround(string theme)
  {
    using var season = app.InSeason(Season.Christmas);
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true, IsMobile = true,
    });
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await Assertions.Expect(page.Locator("[data-testid=snowfall]")).ToHaveAttributeAsync("data-tilt", "on");
    await page.AddStyleTagAsync(new() { Content = File.ReadAllText(Path.Combine(Screens.RepositoryRoot(), "src", "Hoss.Shell", "wwwroot", "app.css")) });

    var shot = new PageScreenshotOptions { Animations = ScreenshotAnimations.Disabled };
    var dressed = await page.ScreenshotAsync(shot);
    Directory.CreateDirectory(Screens.Directory);
    await File.WriteAllBytesAsync(Path.Combine(Screens.Directory, $"41-christmas-app-ground-{theme}-mobile.png"), dressed);
    await page.AddStyleTagAsync(new() { Content = "[data-testid=snowfall], [data-testid=wise-men] { visibility: hidden !important; }" });
    var bare = await page.ScreenshotAsync(shot);

    dressed.SequenceEqual(bare).Should().BeFalse("the snow and the wise men show through the app's launch ground");
  }

  [Fact]
  public async Task FollowThePointerOnADesktop()
  {
    using var season = app.InSeason(Season.Christmas);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = 1280, Height = 800 } });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await Assertions.Expect(page.Locator("[data-testid=snowfall]")).ToHaveAttributeAsync("data-tilt", "on");

    await page.Mouse.MoveAsync(1270, 400, new() { Steps = 4 });
    await page.WaitForFunctionAsync($"() => ({LayerShift})()[0] < -12");
    (-(await NearRangeAsync(page, 0, 1500))[0]).Should().BeInRange(26, 31, "the pointer leans the snow as far as the tilt, no further");
    await page.Mouse.MoveAsync(10, 400, new() { Steps = 4 });
    await page.WaitForFunctionAsync($"() => ({LayerShift})()[0] > 12");
  }

  [Fact]
  public async Task HoldTheSnowStillForReducedMotion()
  {
    using var season = app.InSeason(Season.Christmas);
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true, ReducedMotion = ReducedMotion.Reduce,
    });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await Assertions.Expect(page.Locator("[data-testid=snowfall]")).ToHaveAttributeAsync("data-tilt", "off");

    await TiltAsync(page, 25);
    await page.EvaluateAsync("() => new Promise(r => setTimeout(r, 500))");
    (await page.EvaluateAsync<double[]>(LayerShift)).Should().Equal([0d, 0d], "still snow, no parallax");
    (await page.Locator("[data-testid=snowfall] svg.flake").First.EvaluateAsync<string>("e => getComputedStyle(e).animationName"))
      .Should().Be("none");
  }

  /// <summary>Every falling flake has a body, a highlight and a couple of shadows (wood) or a glow (neon).</summary>
  private static async Task AssertSnowHasVolumeAsync(IPage page)
  {
    var flake = page.Locator("[data-testid=snowfall] [data-depth=near] svg.flake").First;
    (await flake.Locator("path.shine").CountAsync()).Should().Be(1);
    (await flake.EvaluateAsync<string>("e => getComputedStyle(e).filter")).Should().Contain("drop-shadow");
  }

  /// <summary>
  /// The snow on each named button lies on it like a real drift: over its top border (the border runs under it, never
  /// over it) and a little past its top edge and corners, never clipped by the button or anything round it, with one tongue
  /// of the same drift sagging over a corner and down one side edge; above every letter and icon of it, over nothing else a player taps or reads, taking no
  /// tap and changing neither the button's size nor its place.
  /// </summary>
  private static async Task AssertSnowCapsLieOnTheButtonsAsync(IPage page, params string[] buttons)
  {
    await page.EvaluateAsync("document.fonts.ready");
    var problems = await page.EvaluateAsync<string[]>("""
      ids => ids.flatMap(id => {
        const Overhang = 6;
        const b = document.querySelector(`[data-testid=${id}]`);
        if (!b) return [`${id}: not on the page`];
        const cap = b.querySelector('[data-testid=snow-cap]');
        if (!cap) return [`${id}: no snow`];
        const out = [], bs = getComputedStyle(b), cs = getComputedStyle(cap);
        const br = b.getBoundingClientRect(), border = parseFloat(bs.borderTopWidth);
        const driftEl = cap.querySelector('svg.drift'), runEl = cap.querySelector('[data-part=tongue]');
        if (!driftEl) return [`${id}: no drift`];
        if (!runEl) out.push('no tongue of snow down a side');
        if (!cs.filter.includes('drop-shadow')) out.push('the drift and its tongue cast no shadow together');
        const parts = [...cap.querySelectorAll('svg')].map(e => e.getBoundingClientRect()).filter(r => r.width > 0);
        const drift = driftEl.getBoundingClientRect();
        const hit = (a, r) => a.left < r.right - .5 && r.left < a.right - .5 && a.top < r.bottom - .5 && r.top < a.bottom - .5;
        // Where a part's box meets something, whether the snow's painted shape (not just its box) is there: hit-test
        // the overlap pixel by pixel with the snow made hittable for the moment.
        const painted = r => {
          const shapes = [...cap.querySelectorAll('path')];
          shapes.forEach(s => s.style.pointerEvents = 'visiblePainted');
          cap.style.pointerEvents = 'auto';
          try {
            for (const p of parts) {
              if (!hit(p, r)) continue;
              const x0 = Math.max(p.left, r.left), x1 = Math.min(p.right, r.right), y0 = Math.max(p.top, r.top), y1 = Math.min(p.bottom, r.bottom);
              for (let y = y0 + .5; y < y1; y++)
                for (let x = x0 + .5; x < x1; x++)
                  if (document.elementsFromPoint(x, y).some(e => cap.contains(e) && e.tagName === 'path')) return true;
            }
            return false;
          } finally {
            shapes.forEach(s => s.style.pointerEvents = '');
            cap.style.pointerEvents = '';
          }
        };

        if (drift.top > br.top - 1) out.push(`the drift starts ${(drift.top - br.top).toFixed(1)}px below the button's top edge: it sits inside the border, not on it`);
        if (drift.bottom < br.top + border + 3) out.push('the drift does not reach onto the button\'s face');
        for (const r of parts)
          if (r.left < br.left - Overhang || r.right > br.right + Overhang || r.top < br.top - Overhang || r.bottom > br.bottom)
            out.push(`a part of the snow (${r.left.toFixed(0)},${r.top.toFixed(0)} ${r.width.toFixed(0)}x${r.height.toFixed(0)}) overhangs more than ${Overhang}px`);
        if (runEl) {
          const run = runEl.getBoundingClientRect(), side = runEl.dataset.side;
          const edge = side === 'left' ? br.left : br.right;
          if (!(run.left < edge && edge < run.right)) out.push(`the tongue is not on the ${side} edge`);
          if (run.top > drift.top + 1 || run.bottom < drift.bottom + 8) out.push('the tongue does not grow out of the drift and sag down the side');
          if (run.width < 16) out.push(`a thin strip, ${run.width.toFixed(1)}px wide, not a coarse slump of snow`);
        }
        for (let e = b; e && e !== document.documentElement; e = e.parentElement) {
          const s = getComputedStyle(e);
          if (s.overflowX === 'visible' && s.overflowY === 'visible' && s.clipPath === 'none') continue;
          const er = e.getBoundingClientRect();
          if (parts.some(r => r.left < er.left - .5 || r.right > er.right + .5 || r.top < er.top - .5 || r.bottom > er.bottom + .5))
            out.push(`clipped by ${e === b ? 'the button itself' : e.tagName.toLowerCase() + '.' + e.className}`);
        }
        if (cs.pointerEvents !== 'none') out.push('takes taps');

        const walk = document.createTreeWalker(b, NodeFilter.SHOW_TEXT);
        for (let n; (n = walk.nextNode());) {
          if (!n.textContent.trim() || cap.contains(n)) continue;
          const r = document.createRange(); r.selectNodeContents(n);
          for (const t of r.getClientRects()) if (painted(t)) out.push(`over "${n.textContent.trim()}"`);
        }
        for (const icon of b.querySelectorAll('svg')) {
          if (cap.contains(icon)) continue;
          const r = icon.getBoundingClientRect();
          if (r.width > 1 && painted(r)) out.push('over an icon');
        }
        for (const e of document.querySelectorAll('button, a, input, label, h1, h2, p, [role=status], [data-testid=corner-bar]')) {
          if (e === b || e.contains(b) || b.contains(e) || e.closest('[data-season]')) continue;
          const r = e.getBoundingClientRect();
          if (r.width > 1 && r.height > 1 && painted(r)) out.push(`over ${e.dataset.testid ?? e.tagName.toLowerCase()}`);
        }

        cap.style.display = 'none';
        const without = b.getBoundingClientRect();
        cap.style.display = '';
        if (Math.abs(without.width - br.width) > .5 || Math.abs(without.height - br.height) > .5 || Math.abs(without.top - br.top) > .5)
          out.push('changes the button\'s size');
        return out.map(o => `${id}: ${o}`);
      })
      """, buttons);
    problems.Should().BeEmpty($"the snow lies on the buttons' top edge at {page.ViewportSize!.Width}x{page.ViewportSize.Height}");
  }

  /// <summary>Deals are done; bids until trump is named, then plays the leader's first legal card.</summary>
  private static async Task PlayUntilACardIsOnTheFeltAsync(HttpClient api, string code, IReadOnlyDictionary<int, int> ids)
  {
    for (var step = 0; step < 20; step++)
    {
      var game = await GameAsync(api, code);
      var seat = game.CurrentSeat!.Value;
      switch (game.Stage)
      {
        case GameStage.Bidding:
          var ours = new Seat(seat).Team == Team.NorthSouth && game.Bids.All(b => new Seat(b.Seat).Team != Team.NorthSouth || b.Bid == Bid.Pass);
          await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/bids", new { bid = ours ? "One" : "Pass" });
          break;
        case GameStage.SelectingTrump:
          await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/trump", new { suit = "Spades" });
          break;
        case GameStage.Playing:
          await PlayAnyCardAsync(api, code, ids[seat]);
          return;
        default:
          throw new InvalidOperationException($"Unexpected stage {game.Stage} before the first card.");
      }
    }

    throw new InvalidOperationException("No card reached the felt.");
  }

  /// <summary>
  /// The table decked out: the garland on the felt's top edge (behind everything on the felt), a light snow inside the
  /// felt (nine flakes, at most .7 opaque, under the trump mark and the cards), a Santa hat on each of the three seats,
  /// and nothing of it over anything a player taps or reads (the partner's badge on a phone included).
  /// </summary>
  private static async Task AssertTheTableIsDeckedAsync(IPage page, string style)
  {
    var garland = page.Locator("[data-testid=table] > [data-testid=felt-garland]");
    await Assertions.Expect(garland).ToHaveAttributeAsync("data-style", style);
    await Assertions.Expect(garland).ToBeVisibleAsync();
    (await garland.EvaluateAsync<string>("e => getComputedStyle(e).pointerEvents")).Should().Be("none");

    var snow = page.Locator("[data-testid=table] > [data-testid=felt-snow]");
    (await snow.Locator("svg.flake").CountAsync()).Should().Be(9, "a light snow on the felt");
    (await snow.EvaluateAsync<string>("e => getComputedStyle(e).pointerEvents")).Should().Be("none");
    (await snow.Locator("svg.flake").First.EvaluateAsync<double>("e => +getComputedStyle(e).opacity"))
      .Should().BeLessThanOrEqualTo(.7, "the snow stays in the background");

    await Assertions.Expect(page.Locator("[data-testid^=seat-badge-] > [data-testid=santa-hat]")).ToHaveCountAsync(3);
    await AssertDecorationsCoverNothingAsync(page, "the decked table");

    // The cross in the felt's other top corner: still, and clear of the trump mark, the cards, the seats and their tags.
    var cross = page.Locator("[data-testid=table] > [data-testid=felt-cross]");
    await Assertions.Expect(cross).ToHaveAttributeAsync("data-style", style);
    await Assertions.Expect(cross).ToBeInViewportAsync(new() { Ratio = 1 });
    await AssertStillAndClearAsync(page, "[data-testid=felt-cross]",
      "[data-testid=trump-mark] svg, .felt .playing-card, .felt .bid-card, .felt .placeholder, [data-testid^=seat-badge-], " +
      "[data-testid=won-bid], [data-testid^=card-backs-], .felt .label, .felt .caption, [data-testid=felt-season], button");
  }

  /// <summary>
  /// The landing page's small cross: there in season, still, and clear of the logo, the tiles, every text and control.
  /// On a short screen (under 720px tall) the page's own content fills it and the cross stays out of sight.
  /// </summary>
  private static async Task AssertTheLandingCrossStandsClearAsync(IPage page, string style)
  {
    var cross = page.Locator("[data-testid=landing-cross]");
    await Assertions.Expect(cross).ToHaveAttributeAsync("data-style", style);
    (await cross.EvaluateAsync<string>("e => getComputedStyle(e).pointerEvents")).Should().Be("none");
    if (page.ViewportSize!.Height < 720)
    {
      await Assertions.Expect(cross).ToBeHiddenAsync();
      return;
    }

    await Assertions.Expect(cross).ToBeInViewportAsync(new() { Ratio = 1 });
    await AssertStillAndClearAsync(page, "[data-testid=landing-cross]",
      "h1, [data-testid=logo], button, a, input, label, p, h2, section, .tile, .foot, .tagline, [data-testid=corner-bar]");
  }

  /// <summary>The decoration at <paramref name="selector"/> never moves and its box meets none of <paramref name="others"/>.</summary>
  private static async Task AssertStillAndClearAsync(IPage page, string selector, string others)
  {
    var deco = page.Locator(selector);
    (await deco.EvaluateAsync<string>("e => getComputedStyle(e).animationName")).Should().Be("none", $"{selector} stays still");
    var hits = await page.EvaluateAsync<string[]>("""
      ([sel, others]) => {
        const d = document.querySelector(sel).getBoundingClientRect();
        return [...document.querySelectorAll(others)].filter(e => {
          if (e.closest('[data-season]')) return false;
          const r = e.getBoundingClientRect();
          return r.width > 1 && r.height > 1 && r.left < d.right && d.left < r.right && r.top < d.bottom && d.top < r.bottom;
        }).map(e => e.dataset.testid ?? (e.tagName.toLowerCase() + '.' + e.className));
      }
      """, new[] { selector, others });
    hits.Should().BeEmpty($"{selector} keeps clear of what a player taps or reads at {page.ViewportSize!.Width}x{page.ViewportSize.Height}");
  }

  /// <summary>
  /// Nothing the season draws (every decoration carries data-season) is the topmost thing at the middle or near the
  /// corners of anything a player taps or reads: buttons, links, fields, seat badges, cards, the score, the status line.
  /// </summary>
  internal static async Task AssertDecorationsCoverNothingAsync(IPage page, string what)
  {
    await page.EvaluateAsync("document.fonts.ready");
    var covered = await page.EvaluateAsync<string[]>("""
      () => {
        const read = 'button, a, input, label, h1, h2, p, [data-testid^=seat-badge-], .playing-card, [data-testid=status], ' +
          '[data-testid=score-bar] *, [data-testid^=summary-], [data-testid^=won-], [data-testid=hand-summary] .line, .tagline';
        const out = [];
        for (const e of document.querySelectorAll(read)) {
          if (e.closest('[data-season]')) continue;   // a decoration's own parts
          const r = e.getBoundingClientRect();
          if (r.width < 2 || r.height < 2 || getComputedStyle(e).visibility === 'hidden') continue;
          for (const [fx, fy] of [[.5, .5], [.25, .25], [.75, .25], [.25, .75], [.75, .75]]) {
            const x = r.left + r.width * fx, y = r.top + r.height * fy;
            if (x < 0 || y < 0 || x >= innerWidth || y >= innerHeight) continue;
            const top = document.elementFromPoint(x, y);
            const deco = top && top.closest('[data-season]');
            // Over it, or (a hat on a badge) inside it but on its middle.
            if (deco && (!e.contains(deco) || (fx === .5 && fy === .5))) {
              out.push(`${deco.dataset.testid} over ${e.dataset.testid ?? e.tagName.toLowerCase() + '.' + e.className} at ${fx},${fy}`);
              break;
            }
          }
        }
        return out;
      }
      """);
    covered.Should().BeEmpty($"no decoration covers anything to tap or read on {what} at {page.ViewportSize!.Width}x{page.ViewportSize.Height}");
  }

  /// <summary>The wise men cross behind the page (z-index -1, like the snow), faint, and never take a tap.</summary>
  private static async Task AssertWiseMenStayBehindAsync(IPage page, string style)
  {
    var wise = page.Locator("[data-testid=wise-men]");
    await Assertions.Expect(wise).ToHaveAttributeAsync("data-style", style);
    (await wise.Locator("svg.king").CountAsync()).Should().Be(3);
    (await wise.EvaluateAsync<string>("e => getComputedStyle(e).zIndex")).Should().Be("-1");
    (await wise.EvaluateAsync<string>("e => getComputedStyle(e).pointerEvents")).Should().Be("none");
    (await wise.EvaluateAsync<double>("e => +getComputedStyle(e).opacity")).Should().BeLessThanOrEqualTo(.25, "a faded silhouette");

    // A bit bigger than the first procession (54px tall), and walking: every leg of every camel is stepping.
    var phone = page.ViewportSize!.Width < 720;
    (await wise.Locator("svg.king").Last.EvaluateAsync<double>("e => e.getBoundingClientRect().height"))
      .Should().BeGreaterThanOrEqualTo(phone ? 60 : 70, "the lead king rides a bit bigger");
    var stepping = await wise.EvaluateAsync<int[]>("""
      e => [...e.querySelectorAll('svg.king')].map(k =>
        [...k.querySelectorAll('.leg')].filter(l => l.getAnimations().some(a => a.playState === 'running')).length)
      """);
    stepping.Should().Equal([4, 4, 4], "each camel walks on all four legs");

    await AssertTheCrossStandsUnderTheStarAsync(page);
  }

  /// <summary>
  /// The star the kings follow and the small cross under it stay in one column, the cross under the star; where the
  /// procession's low pass runs under the column (a screen 720px wide and tall or more) it stands between the star
  /// and the tallest rider of that pass.
  /// </summary>
  private static async Task AssertTheCrossStandsUnderTheStarAsync(IPage page)
  {
    var cross = page.Locator("[data-testid=landing-cross]");
    if (!await cross.IsVisibleAsync())
      return;
    var star = (await page.Locator("[data-testid=wise-men] svg.guiding-star").BoundingBoxAsync())!;
    var mark = (await cross.BoundingBoxAsync())!;
    ((double)mark.X + mark.Width / 2).Should().BeApproximately((double)star.X + star.Width / 2, 4, "the cross stands in the star's column");
    ((double)mark.Y).Should().BeGreaterThanOrEqualTo(star.Y + star.Height, "the cross is under the star");
    // A phone's riders cross the strip under its foot with the star on their line, and stop short of its column.
    if (page.ViewportSize!.Width < 720)
      return;
    // Both passes walking high (no ground down here): no riders under the column.
    if (await page.Locator("[data-testid=wise-men][data-passes='high']").CountAsync() > 0)
      return;
    // The low pass, the one that ends under the star (the high one crosses under the logo, far above it).
    var riders = (await page.EvaluateAsync<double[]>(RidersAt, .8))[0];
    ((double)mark.Y + mark.Height).Should().BeLessThanOrEqualTo(riders, "and above the riders of the low pass");
  }

  /// <summary>The snow is behind the page (z-index -1) and never takes a tap.</summary>
  private static async Task AssertSnowStaysBehindAsync(IPage page)
  {
    var snow = page.Locator("[data-testid=snowfall]");
    (await snow.Locator(":scope > .layer svg.flake").CountAsync()).Should().BeInRange(16, 32, "a snowfall in three depths");
    (await snow.Locator(":scope > .layer").CountAsync()).Should().Be(3, "far, middle and near");
    (await snow.Locator(":scope > [data-depth=storm] svg.flake").First.EvaluateAsync<double>("e => +getComputedStyle(e).opacity"))
      .Should().Be(0, "the blizzard's extra flakes wait unseen until it blows");
    (await snow.EvaluateAsync<string>("e => getComputedStyle(e).pointerEvents")).Should().Be("none");
    (await snow.EvaluateAsync<string>("e => getComputedStyle(e).zIndex")).Should().Be("-1");
  }

  /// <summary>
  /// The face-down cards paint the season's back: the theme's stripes under a tiled snowflake. The desktop table shows
  /// the other seats' backs around the felt; a phone's table has none, but the token is laid over the theme there too.
  /// </summary>
  private static async Task AssertSnowyCardBacksAsync(IPage page)
  {
    (await page.EvaluateAsync<string>("getComputedStyle(document.documentElement).getPropertyValue('--hoss-card-back')"))
      .Should().Contain("data:image/svg+xml");
    if (page.ViewportSize!.Width < 1024)
      return;
    var back = page.Locator("[data-testid^=card-backs-] .back").First;
    await Assertions.Expect(back).ToBeVisibleAsync();
    (await back.EvaluateAsync<string>("e => getComputedStyle(e).backgroundImage")).Should().Contain("data:image/svg+xml");
  }
}
