using System.Net.Http.Json;
using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Ui.Theme;

namespace Hoss.E2eTests;

/// <summary>
/// Hoss on the screens people hold, in a real browser: a phone turned sideways is asked to turn upright (the table
/// does not fit a 390px-tall strip), the landing page and the lobby fit a short phone (Safari's bars up) without
/// scrolling, and a tablet held upright gets a table scaled up for it: big cards, a felt that is not a tall slot,
/// nothing on top of anything, and the ⓘ and feedback buttons side by side.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class DevicesShould(HossAppFixture app)
{
  [Theory]
  [InlineData(852, 393, true, "wood")]    // iPhone 15 sideways
  [InlineData(734, 343, true, "neon")]    // the same in Safari, its bars up
  [InlineData(1180, 820, false, "wood")]  // iPad Air sideways: the desktop table
  [InlineData(1280, 800, false, "neon")]  // a laptop
  [InlineData(390, 844, false, "wood")]   // a phone upright
  public async Task AskOnlyAPhoneHeldSidewaysToTurnUpright(int width, int height, bool sideways, string theme)
  {
    using var api = app.Api();
    var (code, viewer) = await DesktopShould.IntoTheSecondTrickAsync(api);
    var (lobby, seated) = await LobbyWithOnePlayerAsync(api);
    var table = $"/games/{code}/play?playerId={viewer}";

    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = width, Height = height },
      HasTouch = true,
    });
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");

    foreach (var (path, ready, name) in new[]
             {
               ("/", "[data-testid=play-friends]", "landing"),
               ($"/games/{lobby}?playerId={seated}", "[data-testid=ready]", "lobby"),
               (table, "[data-testid=hand] button[data-testid^=card-]", "table"),
             })
    {
      var page = await context.NewPageAsync();
      await SeatBook.RememberIn(page, path);   // each page holds its own seat
      await page.GotoAsync(path);
      await page.Locator(ready).First.WaitForAsync(new() { State = WaitForSelectorState.Attached });
      var hint = page.Locator("[data-testid=rotate-hint]");
      if (sideways)
      {
        await Assertions.Expect(hint).ToBeVisibleAsync();
        await Assertions.Expect(hint).ToContainTextAsync("TURN YOUR PHONE UPRIGHT");
        var box = (await hint.BoundingBoxAsync())!;
        (box.X, box.Y, box.Width, box.Height).Should().Be((0, 0, width, height), "the card covers the whole screen");
        (await page.EvaluateAsync<int>("document.documentElement.scrollHeight")).Should().Be(height, "nothing scrolls under the card");
        System.IO.Directory.CreateDirectory(Screens.Directory);
        await page.ScreenshotAsync(new() { Path = Path.Combine(Screens.Directory, $"10-rotate-{name}-{theme}-{width}x{height}.png") });
      }
      else
      {
        await Assertions.Expect(hint).ToBeHiddenAsync();
      }
    }
  }

  public static TheoryData<string, int, int, string> ShortPhones() => new()
  {
    { "se-safari", 375, 553, "wood" },
    { "se-safari", 375, 553, "neon" },
    { "android-short", 360, 640, "wood" },
    { "android-short", 360, 640, "neon" },
  };

  /// <summary>The short phones, and an iPad mini held sideways (744px tall: the landing page's fan and sign are tall).</summary>
  public static TheoryData<string, int, int, string> ShortScreens()
  {
    var screens = ShortPhones();
    screens.Add("ipad-mini-sideways", 1133, 744, "wood");
    screens.Add("ipad-mini-sideways", 1133, 744, "neon");
    return screens;
  }

  [Theory]
  [MemberData(nameof(ShortScreens))]
  public Task FitTheLandingPageOnAShortScreen(string device, int width, int height, string theme) =>
    Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"11-landing-{theme}", "/", async page =>
    {
      await page.Locator("input[placeholder='Your name']").FillAsync("Alexandra");
      await page.EvaluateAsync("document.activeElement?.blur()");   // the keyboard closed: the whole landing (typing: JoinByCodeShould)
      await Assertions.Expect(page.Locator("[data-testid=play-friends]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=code-join]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeInViewportAsync(new() { Ratio = 1 });
    }, [(device, width, height)], theme);

  [Theory]
  [MemberData(nameof(ShortScreens))]
  public Task FitTheCodeFieldOnAShortScreen(string device, int width, int height, string theme) =>
    Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"11-landing-code-{theme}", "/", async page =>
    {
      await page.Locator("input[placeholder='Your name']").FillAsync("Alexandra");
      await page.Locator("#code").FillAsync("12345");
      await page.EvaluateAsync("document.activeElement?.blur()");   // the keyboard closed: the whole landing (typing: JoinByCodeShould)
      await Assertions.Expect(page.Locator("[data-testid=code-join]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeInViewportAsync(new() { Ratio = 1 });
    }, [(device, width, height)], theme);

  [Theory]
  [MemberData(nameof(ShortScreens))]
  public Task FitTheBotLevelSheetOnAShortScreen(string device, int width, int height, string theme) =>
    Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"11-landing-sheet-{theme}", "/", async page =>
    {
      await page.Locator("input[placeholder='Your name']").FillAsync("Alexandra");
      await page.ClickAsync("[data-testid=play-bots]");
      await Assertions.Expect(page.Locator("[data-testid=bot-level-Easy]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=bot-level-Medium]")).ToBeInViewportAsync(new() { Ratio = 1 });
    }, [(device, width, height)], theme);

  [Theory]
  [MemberData(nameof(ShortScreens))]
  public async Task FitTheLandingPageWithTheWayBackToAGameOnAShortScreen(string device, int width, int height, string theme)
  {
    using var api = app.Api();
    var (code, viewer) = await DesktopShould.IntoTheSecondTrickAsync(api);

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"11-landing-resume-{theme}", "/", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=resume-score]")).ToBeVisibleAsync();
      await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=code-join]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeInViewportAsync(new() { Ratio = 1 });
    }, [(device, width, height)], theme, seatOf: $"/games/{code}/play?playerId={viewer}");
  }

  [Theory]
  [MemberData(nameof(ShortPhones))]
  public async Task FitTheLobbyOnAShortPhone(string device, int width, int height, string theme)
  {
    using var api = app.Api();
    var (lobby, seated) = await LobbyWithOnePlayerAsync(api);

    // A newcomer: the name field and both teams' JOIN buttons.
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"12-lobby-joining-{theme}", $"/games/{lobby}", async page =>
    {
      await page.Locator("input[placeholder='Your name']").FillAsync("Bob");
      await Assertions.Expect(page.Locator("[data-testid=join-EastWest]")).ToBeEnabledAsync();
    }, [(device, width, height)], theme);

    // A seated player: INVITE / COPY LINK, + ADD BOT and I'M READY.
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"12-lobby-seated-{theme}", $"/games/{lobby}?playerId={seated}", page =>
      Assertions.Expect(page.Locator("[data-testid=ready]")).ToBeEnabledAsync(), [(device, width, height)], theme);
  }

  [Theory]
  [InlineData("ipad-mini", 744, 1133, "wood")]
  [InlineData("ipad-air", 820, 1180, "neon")]
  [InlineData("android-tab", 800, 1280, "wood")]
  [InlineData("ipad-pro-13", 1032, 1376, "neon")]
  public async Task ScaleTheTableUpForATabletHeldUpright(string device, int width, int height, string theme)
  {
    using var api = app.Api();
    var (code, viewer) = await DesktopShould.IntoTheSecondTrickAsync(api);

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"13-tablet-{theme}", $"/games/{code}/play?playerId={viewer}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("PICK A CARD TO PLAY");
      var fit = await page.EvaluateAsync<JsonElement>(Measure);

      fit.GetProperty("handCard").GetDouble().Should().BeGreaterThanOrEqualTo(80, "a tablet's cards are bigger than a phone's");
      fit.GetProperty("trickCard").GetDouble().Should().BeGreaterThanOrEqualTo(80);
      fit.GetProperty("feltRatio").GetDouble().Should().BeInRange(0.7, 1.5, "the felt is a table, not a tall slot");
      fit.GetProperty("overlaps").EnumerateArray().Select(o => o.GetString()).Should().BeEmpty();
      fit.GetProperty("cornerGap").GetDouble().Should().BeInRange(0, 16, "the ⓘ button sits next to the corner bar (sound, settings, feedback)");
      fit.GetProperty("cornerRise").GetDouble().Should().BeLessThan(4, "the ⓘ and the corner bar are on one line");
      await Screens.AssertTrumpMarkClearAsync(page, $"a trick on a {device}");
    }, [(device, width, height)], theme);
  }

  /// <summary>Tablets held upright, from the smallest to the largest: iPad mini, iPad Air, iPad Pro 12.9" and 13".</summary>
  private static readonly (string Name, int Width, int Height)[] UprightTablets =
  [
    ("ipad-mini", 744, 1133),
    ("ipad-air", 820, 1180),
    ("ipad-pro-12.9", 1024, 1366),
    ("ipad-pro-13", 1032, 1376),
  ];

  /// <summary>The iOS app on an iPad with Face ID: the status bar and the home indicator.</summary>
  private static readonly Screens.SafeArea IpadApp = new(24, 20);

  /// <summary>
  /// An upright tablet's landing page is the phone's column scaled up, as the table is: about two thirds of the width or
  /// more, every control on screen with nothing to scroll, the foot's links clear of the column, in both themes, in
  /// English and Spanish, with every link the flags add, with and without the way back to a game, in Safari and in the
  /// iOS app (its status bar and home indicator).
  /// </summary>
  [Theory]
  [InlineData("wood", false, "en", false)]
  [InlineData("wood", true, "en", true)]
  [InlineData("neon", false, "en", true)]
  [InlineData("neon", true, "en", false)]
  [InlineData("wood", false, "es", true)]
  [InlineData("wood", true, "es", false)]
  [InlineData("neon", false, "es", false)]
  [InlineData("neon", true, "es", true)]
  public async Task ScaleTheLandingPageUpForATabletHeldUpright(string theme, bool resume, string language, bool inApp)
  {
    using var flags = app.WithFlags(HossFeatures.Records, HossFeatures.Spanish, HossFeatures.LearnMode);
    var picked = language == "es" ? new Dictionary<string, string> { ["hoss-settings"] = """{"language":"es"}""" } : null;
    string? seatOf = null;
    if (resume)
    {
      using var api = app.Api();
      var (code, viewer) = await DesktopShould.IntoTheSecondTrickAsync(api);
      seatOf = $"/games/{code}/play?playerId={viewer}";
    }
    var insets = inApp ? IpadApp : null;

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"15-tablet-landing{(resume ? "-resume" : "")}{(inApp ? "-app" : "")}-{language}-{theme}", "/",
      async page =>
      {
        if (resume)
          await Assertions.Expect(page.Locator("[data-testid=resume-score]")).ToBeVisibleAsync();
        foreach (var testId in new[] { "play-friends", "play-bots", "code-join", "learn-to-play", "records-link", "legal-links" })
          await Assertions.Expect(page.Locator($"[data-testid={testId}]")).ToBeInViewportAsync(new() { Ratio = 1 });
        await page.EvaluateAsync("document.fonts.ready");
        var fit = await page.EvaluateAsync<JsonElement>(TabletLandingFit);
        var width = page.ViewportSize!.Width;
        fit.GetProperty("column").GetDouble().Should().BeGreaterThanOrEqualTo(0.6 * width,
          $"the landing column takes most of a {width}px tablet, as the table does");
        fit.GetProperty("titleRows").EnumerateArray().Select(r => r.GetInt32()).Should().OnlyContain(r => r == 1,
          "each tile's title keeps one row");
        fit.GetProperty("footOverlaps").EnumerateArray().Select(o => o.GetString()).Should().BeEmpty(
          $"the foot's links in the corner stay clear of the column at {width}x{page.ViewportSize.Height}");
        if (insets is not null)
          await Screens.AssertClearOfSafeAreaAsync(page, insets, "the landing page in the iPad app");
      }, UprightTablets, theme, storage: picked, seatOf: seatOf, safeArea: insets);
  }

  /// <summary>
  /// An upright tablet's lobby: the page under the header is the phone's column scaled up, most of the width, centred in
  /// the height under the header (no longer small at the top of a tall screen), nothing to scroll; for a newcomer (the
  /// name field and the JOIN buttons) and a seated player (I'M READY), in both themes and in English and Spanish.
  /// </summary>
  [Theory]
  [InlineData("wood", "en")]
  [InlineData("neon", "es")]
  public async Task ScaleTheLobbyUpForATabletHeldUpright(string theme, string language)
  {
    using var flags = app.WithFlags(HossFeatures.Spanish);
    var picked = language == "es" ? new Dictionary<string, string> { ["hoss-settings"] = """{"language":"es"}""" } : null;
    using var api = app.Api();
    var (lobby, seated) = await LobbyWithOnePlayerAsync(api);

    foreach (var (step, path, last) in new[]
             {
               ("joining", $"/games/{lobby}", "[data-testid=status]"),
               ("seated", $"/games/{lobby}?playerId={seated}", "[data-testid=ready]"),
             })
      await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"15-tablet-lobby-{step}-{language}-{theme}", path, async page =>
      {
        await Assertions.Expect(page.Locator(last)).ToBeInViewportAsync(new() { Ratio = 1 });
        await page.EvaluateAsync("document.fonts.ready");
        var fit = await page.EvaluateAsync<JsonElement>(TabletLobbyFit, last);
        var (width, height) = (page.ViewportSize!.Width, page.ViewportSize.Height);
        fit.GetProperty("column").GetDouble().Should().BeGreaterThanOrEqualTo(0.6 * width, $"the lobby takes most of a {width}px tablet");
        fit.GetProperty("tall").GetDouble().Should().BeGreaterThanOrEqualTo(0.5 * height, $"the lobby fills a {height}px tall tablet");
        Math.Abs(fit.GetProperty("above").GetDouble() - fit.GetProperty("below").GetDouble()).Should().BeLessThan(24,
          "the lobby sits in the middle of the height under its header");
      }, UprightTablets, theme, storage: picked);
  }

  /// <summary>
  /// An upright tablet's hand summary and game-won screen: the phone's, scaled up with the page, most of the width and
  /// nothing to scroll, the won screen one column (its headline, the hand-by-hand table inside its box, the buttons) and
  /// never the wide screen's two, in both themes and in English and Spanish.
  /// </summary>
  [Fact]
  public async Task ScaleTheHandSummaryAndTheWonScreenUpForATabletHeldUpright()
  {
    using var flags = app.WithFlags(HossFeatures.Spanish);
    using var api = app.Api();
    var (code, ids) = await PhoneFitShould.SeatAsync(api);
    var table = $"/games/{code}/play?playerId={ids[0]}";

    await PhoneFitShould.PlayHandAsync(api, code, ids);
    foreach (var (theme, language) in TabletLooks)
      await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"15-tablet-hand-summary-{language}-{theme}", table, async page =>
      {
        await page.Locator("[data-testid=hand-summary]").WaitForAsync();
        await page.WaitForFunctionAsync(PhoneFitShould.Settled);
        var width = page.ViewportSize!.Width;
        var summary = (await page.Locator("[data-testid=hand-summary]").BoundingBoxAsync())!;
        ((double)summary.Width).Should().BeGreaterThanOrEqualTo(0.6 * width, $"the hand summary takes most of a {width}px tablet");
        await Assertions.Expect(page.Locator("[data-testid=next-hand]")).ToBeInViewportAsync(new() { Ratio = 1 });
      }, UprightTablets, theme, storage: Language(language));

    for (var hand = 2; (await PhoneFitShould.GameAsync(api, code)).Stage != GameStage.Finished; hand++)
    {
      hand.Should().BeLessThan(60, "North-South bids one every hand, so they reach 31 long before this");
      await PhoneFitShould.PlayHandAsync(api, code, ids);
    }

    foreach (var (theme, language) in TabletLooks)
      await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"15-tablet-game-won-{language}-{theme}", table, async page =>
      {
        await page.Locator("[data-testid=history-row]").Last.WaitForAsync();
        await page.WaitForFunctionAsync(PhoneFitShould.Settled);
        var fit = await page.EvaluateAsync<JsonElement>(TabletWonFit);
        var width = page.ViewportSize!.Width;
        fit.GetProperty("column").GetDouble().Should().BeGreaterThanOrEqualTo(0.6 * width, $"the won screen takes most of a {width}px tablet");
        fit.GetProperty("stacked").GetBoolean().Should().BeTrue("the hand-by-hand table sits under the headline, in one column");
        fit.GetProperty("spill").EnumerateArray().Select(c => c.GetString()).Should().BeEmpty("the hand-by-hand table fits its box");
        await Assertions.Expect(page.Locator("[data-testid=play-again]")).ToBeInViewportAsync(new() { Ratio = 1 });
        await Assertions.Expect(page.Locator("[data-testid=home]")).ToBeInViewportAsync(new() { Ratio = 1 });
      }, UprightTablets, theme, storage: Language(language));
  }

  private static readonly (string Theme, string Language)[] TabletLooks = [("wood", "en"), ("neon", "en"), ("wood", "es"), ("neon", "es")];

  private static Dictionary<string, string>? Language(string language) =>
    language == "es" ? new Dictionary<string, string> { ["hoss-settings"] = """{"language":"es"}""" } : null;

  /// <summary>The landing column's width, each tile title's rows, and any of the column's pieces the foot's links overlap.</summary>
  private const string TabletLandingFit = """
    () => {
      const R = e => e.getBoundingClientRect();
      const rows = e => { const range = document.createRange(); range.selectNodeContents(e);
        return new Set([...range.getClientRects()].filter(r => r.width > 1).map(r => Math.round(r.top))).size; };
      const foot = R(document.querySelector('.foot'));
      const footOverlaps = [...document.querySelectorAll('.landing > :not(.foot), .landing .form > *')].filter(e => {
        const r = R(e);
        return r.width > 1 && Math.min(r.right, foot.right) - Math.max(r.left, foot.left) > 0 && Math.min(r.bottom, foot.bottom) - Math.max(r.top, foot.top) > 0;
      }).map(e => e.dataset.testid ?? e.className);
      return {
        column: R(document.querySelector('.landing')).width,
        titleRows: [...document.querySelectorAll('.tile-title')].map(rows),
        footOverlaps,
      };
    }
    """;

  /// <summary>The lobby column's width and height, and the room above it (under the header) and below it.</summary>
  private const string TabletLobbyFit = """
    last => {
      const R = s => document.querySelector(s).getBoundingClientRect();
      const header = R('.lobby-header'), first = R('.code-panel'), end = R(last), column = R('.code-panel');
      return { column: column.width, tall: end.bottom - first.top, above: first.top - header.bottom, below: innerHeight - end.bottom };
    }
    """;

  /// <summary>The won screen's width, whether the hand-by-hand table sits under the headline, and any of its cells that spill.</summary>
  private const string TabletWonFit = """
    () => {
      const R = s => document.querySelector(s).getBoundingClientRect();
      const won = R('[data-testid=game-won]'), headline = R('[data-testid=won-headline]'), history = R('[data-testid=hand-history]');
      const spill = [...document.querySelectorAll('[data-testid=hand-history] th, [data-testid=hand-history] td')]
        .filter(c => { const r = c.getBoundingClientRect(); return r.right > history.right + 1 || r.right > innerWidth; })
        .map(c => c.textContent.trim());
      return { column: Math.min(won.width, history.width), stacked: history.top > headline.bottom, spill };
    }
    """;

  [Fact]
  public async Task KeepTheSidePanelsTricksOnOneLineOnASmallTabletHeldSideways()
  {
    using var api = app.Api();
    var (code, viewer) = await DesktopShould.IntoTheSecondTrickAsync(api);

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, "13-tablet-sideways-wood", $"/games/{code}/play?playerId={viewer}", async page =>
    {
      var tricks = page.Locator("[data-testid=panel-tricks] [data-testid=tricks-line]");
      await Assertions.Expect(tricks).ToBeVisibleAsync();
      var need = (await page.Locator("[data-testid=panel-tricks] [data-testid=need]").BoundingBoxAsync())!;
      var line = (await tricks.BoundingBoxAsync())!;
      (need.Y - line.Y).Should().BeLessThan(need.Height / 2, "NEED 2 stays on the TRICKS line");
    }, [("ipad-mini-sideways", 1133, 744)]);
  }

  /// <summary>
  /// The app (and Safari, edge to edge) draws under an iPhone's notch / Dynamic Island and home indicator: the theme's
  /// ground fills those bands, and nothing a player taps or reads goes there. iPhone 15/16 Pro (59px / 34px) in both
  /// themes, and an iPhone SE's status bar (20px, no home indicator). Every screen still fits without scrolling.
  /// </summary>
  [Theory]
  [InlineData("iphone-pro-app", 393, 852, 59, 34, "wood")]
  [InlineData("iphone-pro-app", 393, 852, 59, 34, "neon")]
  [InlineData("iphone-se-app", 375, 667, 20, 0, "wood")]
  public async Task KeepControlsAndTextOutOfTheNotchAndHomeIndicatorBands(string device, int width, int height, int top, int bottom,
    string theme)
  {
    using var api = app.Api();
    var (code, viewer) = await DesktopShould.IntoTheSecondTrickAsync(api);
    var (lobby, seated) = await LobbyWithOnePlayerAsync(api);
    var insets = new Screens.SafeArea(top, bottom);

    foreach (var (name, path, prepare) in new (string, string, Func<IPage, Task>)[]
             {
               ("landing", "/", page => Assertions.Expect(page.Locator("[data-testid=play-friends]")).ToBeVisibleAsync()),
               ("bot-sheet", "/", async page =>
               {
                 await page.Locator("input[placeholder='Your name']").FillAsync("Alexandra");
                 await page.ClickAsync("[data-testid=play-bots]");
                 await Assertions.Expect(page.Locator("[data-testid=bot-level-Easy]")).ToBeVisibleAsync();
               }),
               ("lobby", $"/games/{lobby}?playerId={seated}", page => Assertions.Expect(page.Locator("[data-testid=ready]")).ToBeEnabledAsync()),
               ("table", $"/games/{code}/play?playerId={viewer}",
                 page => Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("PICK A CARD TO PLAY")),
             })
    {
      await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"14-safe-area-{name}-{theme}", path, async page =>
      {
        await prepare(page);
        await Screens.AssertClearOfSafeAreaAsync(page, insets, $"the {name} on an {device}");
      }, [(device, width, height)], theme, safeArea: insets);
    }
  }

  /// <summary>
  /// The smallest phone drawn edge to edge (iPhone SE's 375×553 with an iPhone's notch and home-indicator bands): the
  /// landing page still fits without scrolling, with or without the way back to a game, with Records shown, in season,
  /// in both themes and in English and Spanish; RECORDS stays on screen and nothing a player taps or reads goes into the bands.
  /// </summary>
  [Theory]
  [InlineData("wood", false, "en")]
  [InlineData("wood", true, "en")]
  [InlineData("neon", false, "en")]
  [InlineData("neon", true, "en")]
  [InlineData("wood", false, "es")]
  [InlineData("wood", true, "es")]
  [InlineData("neon", false, "es")]
  [InlineData("neon", true, "es")]
  public async Task FitTheLandingPageOnAShortPhoneWithASafeArea(string theme, bool resume, string language)
  {
    using var season = app.InSeason(Season.Christmas);
    using var flags = app.WithFlags(HossFeatures.Records, HossFeatures.Spanish);
    var picked = language == "es" ? new Dictionary<string, string> { ["hoss-settings"] = """{"language":"es"}""" } : null;
    string? seatOf = null;
    if (resume)
    {
      using var api = app.Api();
      var (code, viewer) = await DesktopShould.IntoTheSecondTrickAsync(api);
      seatOf = $"/games/{code}/play?playerId={viewer}";
    }

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"11-landing-safe-area{(resume ? "-resume" : "")}-{language}-{theme}", "/", async page =>
    {
      if (resume)
        await Assertions.Expect(page.Locator("[data-testid=resume-score]")).ToBeVisibleAsync();
      foreach (var testId in new[] { "play-bots", "code-join", "records-link", "legal-links" })
        await Assertions.Expect(page.Locator($"[data-testid={testId}]")).ToBeInViewportAsync(new() { Ratio = 1 });
      if (!resume)
        await Assertions.Expect(page.Locator("[data-testid=play-friends]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Screens.AssertClearOfSafeAreaAsync(page, Screens.SafeArea.DynamicIsland, "the landing page on a short phone");
      var fit = await page.EvaluateAsync<JsonElement>(ShortLandingFit);
      fit.GetProperty("logo").GetDouble().Should().BeGreaterThanOrEqualTo(62, "the sign keeps the short phone's size (62px), insets or not");
      fit.GetProperty("capToTitle").EnumerateArray().Select(c => c.GetDouble()).Should().OnlyContain(c => c >= 0,
        "each tile's snow cap stays clear of its title");
      if (resume)
        fit.GetProperty("stripToName").GetDouble().Should().BeGreaterThanOrEqualTo(8, "clear air between the way back and the name field");
    }, [("se-island", 375, 553)], theme, storage: picked, seatOf: seatOf, safeArea: Screens.SafeArea.DynamicIsland);
  }

  /// <summary>The landing page's sign height, each tile's snow cap to its title, and the way back's strip to the name field.</summary>
  private const string ShortLandingFit = """
    () => {
      const box = s => document.querySelector(s)?.getBoundingClientRect();
      const capToTitle = [...document.querySelectorAll('.tile')].map(tile => {
        const cap = tile.querySelector('[data-testid=snow-cap]').getBoundingClientRect(), range = document.createRange();
        range.selectNodeContents(tile.querySelector('.tile-title'));
        return range.getBoundingClientRect().top - cap.bottom;
      });
      const strip = box('[data-testid=resume-strip]');
      return { logo: box('h1').height, capToTitle, stripToName: strip ? box('.name-field').top - strip.bottom : 0 };
    }
    """;

  /// <summary>Card sizes, the felt's width/height, overlapping controls and the ⓘ/feedback corner, measured in the page.</summary>
  private const string Measure = """
    () => {
      const box = s => document.querySelector(s)?.getBoundingClientRect();
      const groups = {
        seat: '[data-testid^=seat-badge-]',
        tricks: '[data-testid=tricks-line]', status: '[data-testid=status]', mine: '[data-testid=my-badge]',
        hand: '[data-testid=hand] button[data-testid^=card-]', action: '.actions button', score: '[data-testid=game-score]',
        info: '[data-testid=game-info]', corner: '[data-testid=corner-bar]',
        trick: '[data-testid=trick-area] [data-testid^=trick-]:not([data-testid=trick-area]):not([data-testid=trick-caption])',
      };
      const items = Object.entries(groups).flatMap(([g, s]) => [...document.querySelectorAll(s)]
        .filter(e => e.getBoundingClientRect().width > 1).map(e => [g, e]));
      const overlaps = [];
      for (let i = 0; i < items.length; i++) for (let j = i + 1; j < items.length; j++) {
        const [ga, a] = items[i], [gb, b] = items[j];
        if (ga === gb || a.contains(b) || b.contains(a)) continue;
        const ra = a.getBoundingClientRect(), rb = b.getBoundingClientRect();
        if (Math.min(ra.right, rb.right) - Math.max(ra.left, rb.left) > 2 && Math.min(ra.bottom, rb.bottom) - Math.max(ra.top, rb.top) > 2)
          overlaps.push(`${ga} ${a.dataset.testid ?? a.textContent.trim()} over ${gb} ${b.dataset.testid ?? b.textContent.trim()}`);
      }
      const felt = box('[data-testid=table]'), info = box('[data-testid=game-info]'), corner = box('[data-testid=corner-bar]');
      return {
        handCard: box('[data-testid=hand] button[data-testid^=card-]').width,
        trickCard: box('[data-testid=trick-area] .playing-card').width,
        feltRatio: felt.width / felt.height,
        overlaps,
        cornerGap: corner.left - info.right,
        cornerRise: Math.abs(corner.top - info.top),
      };
    }
    """;

  /// <summary>A lobby with one player seated (and the token learnt): the code and that player.</summary>
  private static async Task<(int Code, int PlayerId)> LobbyWithOnePlayerAsync(HttpClient api)
  {
    var created = await api.PostAsync("/api/games", content: null);
    created.EnsureSuccessStatusCode();
    var code = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("gameId").GetInt32();
    var joined = await api.PostAsJsonAsync($"/api/games/{code}/players", new { name = "Alexandra", team = "NorthSouth" });
    joined.EnsureSuccessStatusCode();
    return (code, (await joined.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("playerId").GetInt32());
  }
}
