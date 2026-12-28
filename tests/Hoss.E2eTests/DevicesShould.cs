using System.Net.Http.Json;
using System.Text.Json;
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
        await page.ScreenshotAsync(new() { Path = Path.Join(Screens.Directory, $"10-rotate-{name}-{theme}-{width}x{height}.png") });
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

  /// <summary>A lobby with bots, each one's level a button (its widest word, MEDIUM), and the sheet that changes one.</summary>
  [Theory]
  [MemberData(nameof(ShortPhones))]
  [InlineData("phone", 390, 844, "wood")]
  [InlineData("phone", 390, 844, "neon")]
  public async Task FitALobbyWithBotsOnAPhone(string device, int width, int height, string theme)
  {
    using var api = app.Api();
    var (lobby, seated) = await LobbyWithOnePlayerAsync(api);
    foreach (var team in new[] { "NorthSouth", "EastWest", "EastWest" })
      (await api.PostAsJsonAsync($"/api/games/{lobby}/players/{seated}/bots", new { team, level = "Medium" })).EnsureSuccessStatusCode();

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"12-lobby-bots-{theme}", $"/games/{lobby}?playerId={seated}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid^=change-level-]")).ToHaveCountAsync(3);
      var seat = (await page.Locator("[data-testid=seat-1]").BoundingBoxAsync())!;
      await page.Mouse.ClickAsync(seat.X + seat.Width - 8, seat.Y + 8);   // the seat's corner, away from the level: the whole seat takes the tap
      await page.Locator("[data-testid=bot-level-close]").ClickAsync();
      await Assertions.Expect(page.Locator("[data-testid=change-level-1]")).ToBeFocusedAsync();
      await page.EvaluateAsync("document.activeElement?.blur()");
    }, [(device, width, height)], theme);

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"12-lobby-bot-level-{theme}", $"/games/{lobby}?playerId={seated}", async page =>
    {
      await page.Locator("[data-testid=change-level-1]").ClickAsync();
      await Assertions.Expect(page.Locator("[data-testid=bot-level-Easy]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=bot-level-Medium] [data-testid=level-now]")).ToBeInViewportAsync(new() { Ratio = 1 });
    }, [(device, width, height)], theme);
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
      fit.GetProperty("cornerRise").GetDouble().Should().BeLessThan(1, "the ⓘ and the corner bar are on one line");
      await Screens.AssertTrumpMarkClearAsync(page, $"a trick on a {device}");
    }, [(device, width, height)], theme);
  }

  /// <summary>
  /// The table's Leave game and ⓘ pill and the corner bar (sound, settings, feedback) read as one row: level at the top
  /// and the bottom, and a small gap apart, on every current iPad, upright and sideways, edge to edge as the app draws it
  /// (the status bar's band on top) and as a browser tab does (no band); also in a smaller window (the table's column is
  /// narrower than the screen there), on a phone and on desktops.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task KeepTheTablesButtonsOnOneLineWithTheCornerBar(string theme)
  {
    using var api = app.Api();
    var (code, viewer) = await DesktopShould.IntoTheSecondTrickAsync(api);
    var table = $"/games/{code}/play?playerId={viewer}";
    // iPad mini, iPad 10.2, iPad and Air 11, Pro 11 (M4), Air 13, Pro 13 (M4).
    (int Width, int Height)[] upright = [(744, 1133), (810, 1080), (820, 1180), (834, 1210), (1024, 1366), (1032, 1376)];
    (int Width, int Height)[] others = [(1000, 700), (390, 844), (344, 882), (1280, 800), (1920, 1080)];
    var problems = new List<string>();

    foreach (var top in new[] { 24, 0 })   // an iPad's status bar, then none
    {
      await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ReducedMotion = ReducedMotion.Reduce });
      await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
      await context.AddInitScriptAsync(new Screens.SafeArea(top, 0).Script);
      await SeatBook.RememberIn(context, table);
      var page = await context.NewPageAsync();
      await page.GotoAsync(table);
      await page.Locator("[data-testid=leave-game]").WaitForAsync();
      await page.EvaluateAsync("document.fonts.ready");

      foreach (var (width, height) in upright.Concat(upright.Select(s => (Width: s.Height, Height: s.Width))).Concat(others))
      {
        await page.SetViewportSizeAsync(width, height);
        // Two frames: the media queries of the new size have applied and the page is laid out by them.
        await page.EvaluateAsync("() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)))");
        var leave = (await page.Locator("[data-testid=leave-game]").BoundingBoxAsync())!;
        var info = (await page.Locator("[data-testid=game-info]").BoundingBoxAsync())!;
        var bar = (await page.Locator(FeedbackShould.Corner).BoundingBoxAsync())!;
        var gap = bar.X - (info.X + info.Width);
        if (new[] { leave, info }.Any(b => Math.Abs(b.Y - bar.Y) > .5 || Math.Abs(b.Y + b.Height - bar.Y - bar.Height) > .5) || gap is < 4 or > 10)
          problems.Add($"{width}x{height}, {top}px status bar: Leave game at {leave.Y:0.0}, ⓘ at {info.Y:0.0}, the corner bar at {bar.Y:0.0}, {gap:0.0}px apart");
      }
    }

    string.Join("; ", problems).Should().BeEmpty($"Leave game and ⓘ sit level with the corner bar, just left of it ({theme})");
  }

  /// <summary>
  /// Tablets held sideways (iPad 1024×768, iPad mini 1133×744, iPad Air 1180×820, iPad Pro 13 1376×1032):
  /// the trump watermark stays large and clear (matching portrait scale instead of collapsing on shorter landscape
  /// felts), the side panel stays trim so the felt claims at least half the width, and the cards scale up from the
  /// cramped 76px default without overlapping controls or clipping the side panel's facts.
  /// </summary>
  [Theory]
  [InlineData("ipad-1024-landscape", 1024, 768, "wood")]
  [InlineData("ipad-mini-landscape", 1133, 744, "wood")]
  [InlineData("ipad-air-landscape", 1180, 820, "neon")]
  [InlineData("ipad-pro-13-landscape", 1376, 1032, "wood")]
  public async Task ScaleTheTableUpForATabletHeldSideways(string device, int width, int height, string theme)
  {
    using var api = app.Api();
    var (code, viewer) = await DesktopShould.IntoTheSecondTrickAsync(api);

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"13-tablet-landscape-{theme}", $"/games/{code}/play?playerId={viewer}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("PICK A CARD TO PLAY");
      var fit = await page.EvaluateAsync<JsonElement>(Measure);

      fit.GetProperty("handCard").GetDouble().Should().BeGreaterThanOrEqualTo(86, "iPad landscape hand cards scale up beyond the cramped 76px default");
      fit.GetProperty("trickCard").GetDouble().Should().BeGreaterThanOrEqualTo(86, "iPad landscape trick cards scale up beyond the cramped 76px default");
      if (height >= 1000)
      {
        fit.GetProperty("handCard").GetDouble().Should().BeGreaterThanOrEqualTo(104, "a large iPad in landscape gets large hand cards");
        fit.GetProperty("trickCard").GetDouble().Should().BeGreaterThanOrEqualTo(104, "a large iPad in landscape gets large trick cards");
      }

      fit.GetProperty("trumpMark").GetDouble().Should().BeGreaterThanOrEqualTo(170, "the trump indicator on the felt matches portrait proportions instead of shrinking");
      fit.GetProperty("sideWidth").GetDouble().Should().BeLessThanOrEqualTo(280, "the sidebar stays trim so it does not crowd the table");
      (fit.GetProperty("feltWidth").GetDouble() / width).Should().BeGreaterThanOrEqualTo(0.48, "the play area makes full use of the wider landscape screen");
      fit.GetProperty("panelTrumpCut").GetBoolean().Should().BeFalse("the sidebar's trump name is not truncated");
      fit.GetProperty("overlaps").EnumerateArray().Select(o => o.GetString()).Should().BeEmpty();
      await Screens.AssertTrumpMarkClearAsync(page, $"a trick on a {device}");
    }, [(device, width, height)], theme);
  }

  /// <summary>
  /// The app on a tablet held sideways is shorter than the screen by its status bar and home indicator (24 and 20 px), and the
  /// layout's height breakpoints don't see that: the trick's cards and names still keep off each other and off the race for
  /// the bid, and so do the suits while trump is named (an iPad Air's own card once lay over the partner's card and name).
  /// </summary>
  [Theory]
  [InlineData("ipad-mini", 1133, 744)]
  [InlineData("ipad-10", 1080, 810)]
  [InlineData("ipad-air-11", 1180, 820)]
  [InlineData("ipad-pro-11", 1210, 834)]
  public async Task KeepTheTrickApartInTheAppOnATabletHeldSideways(string device, int width, int height)
  {
    using var api = app.Api();
    var (code, ids) = await PhoneFitShould.SeatAsync(api);
    var insets = new Screens.SafeArea(24, 20);
    var problems = new List<string>();
    async Task<int> SeatToMoveAsync() => (await PhoneFitShould.GameAsync(api, code)).CurrentSeat!.Value;
    async Task ApartAsync(string step, int seat, string ready, string[] things) =>
      await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"13-tablet-app-{step}", $"/games/{code}/play?playerId={ids[seat]}", async page =>
      {
        await page.Locator(ready).First.WaitForAsync();
        await page.EvaluateAsync("document.fonts.ready");
        await page.WaitForFunctionAsync(PhoneFitShould.Settled);
        var overlaps = await page.EvaluateAsync<string[]>("""
          things => {
            const found = things.flatMap(s => [...document.querySelectorAll(s)].map(e => ({ e, name: `${e.closest('[data-place]')?.dataset.place ?? ''} ${e.className} ${e.dataset.testid ?? ''}`.trim(), r: e.getBoundingClientRect() })))
              .filter(t => t.r.width > 0 && t.r.height > 0);
            return found.flatMap((a, i) => found.slice(i + 1).map(b => {
              const w = Math.min(a.r.right, b.r.right) - Math.max(a.r.left, b.r.left), h = Math.min(a.r.bottom, b.r.bottom) - Math.max(a.r.top, b.r.top);
              const onTheLine = a.e.matches('[data-testid=race-flag]') && b.e.matches('.track');   // a short felt's bid sits on the bar
              return w > 1 && h > 1 && !onTheLine && !a.e.contains(b.e) && !b.e.contains(a.e) ? `${a.name} over ${b.name} (${Math.round(w)}x${Math.round(h)})` : null;
            })).filter(o => o);
          }
          """, things);
        problems.AddRange(overlaps.Select(o => $"{step}: {o}"));
      }, [(device, width, height)], safeArea: insets);

    var dealer = (await PhoneFitShould.GameAsync(api, code)).Dealer!.Value;
    await PhoneFitShould.PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids[dealer] });
    foreach (var bid in new[] { "Four", "Pass", "Pass", "Pass" })
      await PhoneFitShould.PostAsync(api, $"/api/games/{code}/players/{ids[await SeatToMoveAsync()]}/bids", new { bid });
    var picker = await SeatToMoveAsync();
    await ApartAsync("trump", picker, "[data-testid=trump-choice]",
      ["[data-testid^=trump-suit-]", "[data-testid=race-flag]", "[data-testid=trick-race] .track", "[data-testid^=total-]"]);
    await PhoneFitShould.PostAsync(api, $"/api/games/{code}/players/{ids[picker]}/trump", new { suit = "Spades" });

    for (var play = 0; play < 7; play++)   // the last to play in the second trick sees the other three cards
      await PhoneFitShould.PlayAnyCardAsync(api, code, ids[await SeatToMoveAsync()]);
    await ApartAsync("trick", await SeatToMoveAsync(), "[data-testid=trick-top] .playing-card",
      ["[data-testid=trick-area] .playing-card", "[data-testid=trick-area] .placeholder", "[data-testid=trick-area] .slot > .label",
       "[data-testid=race-flag]", "[data-testid=trick-race] .track", "[data-testid^=total-]"]);

    string.Join("; ", problems).Should().BeEmpty($"nothing lies over anything else on the felt in the app on an {device} held sideways");
  }

  /// <summary>
  /// The screens around the table on a tablet held upright are the phone's, scaled up as the table is: the landing page,
  /// the lobby, the hand summary and the game won are each drawn at least a quarter bigger than on a phone (one control
  /// measured on both), not a phone-sized column in an empty screen. Every one still fits without scrolling, the control
  /// is wholly on screen and the corner bar covers nothing.
  /// </summary>
  [Theory]
  [InlineData("ipad-mini", 744, 1133, "wood")]
  [InlineData("ipad-pro-13", 1032, 1376, "neon")]
  public async Task ScaleTheScreensAroundTheTableUpForATabletHeldUpright(string device, int width, int height, string theme)
  {
    using var api = app.Api();
    (string, int, int) tablet = (device, width, height), phone = ("mobile", 390, 844);

    async Task ScaledUpAsync(string screen, string path, string control, Func<IPage, Task> ready, string? seatOf = null)
    {
      var onPhone = await HeightAsync(phone, $"14-phone-{screen}-{theme}", path, control, ready, theme, seatOf);
      var onTablet = await HeightAsync(tablet, $"14-tablet-{screen}-{theme}", path, control, ready, theme, seatOf);
      onTablet.Should().BeGreaterThanOrEqualTo(onPhone * 1.25,
        $"the {screen} on a {device} held upright is the phone's scaled up ({control}: {onPhone:0}px on a phone, {onTablet:0}px)");
    }

    await ScaledUpAsync("landing", "/", "[data-testid=play-bots]", page => page.Locator("[data-testid=play-bots]").WaitForAsync());

    var (lobby, seated) = await LobbyWithOnePlayerAsync(api);
    await ScaledUpAsync("lobby", $"/games/{lobby}?playerId={seated}", "[data-testid=ready]",
      page => Assertions.Expect(page.Locator("[data-testid=ready]")).ToBeEnabledAsync());

    var (code, ids) = await PhoneFitShould.SeatAsync(api);
    var table = $"/games/{code}/play?playerId={ids[0]}";
    await PhoneFitShould.PlayHandAsync(api, code, ids);
    await ScaledUpAsync("hand-summary", table, "[data-testid=next-hand]",
      page => page.Locator("[data-testid=hand-summary]").WaitForAsync());

    for (var hand = 2; (await PhoneFitShould.GameAsync(api, code)).Stage != Hoss.Domain.GameStage.Finished; hand++)
    {
      hand.Should().BeLessThan(60, "North-South bids one every hand, so they reach 31 long before this");
      await PhoneFitShould.PlayHandAsync(api, code, ids);
    }
    await ScaledUpAsync("game-won", table, "[data-testid=won-headline]",
      page => page.Locator("[data-testid=history-row]").Last.WaitForAsync());
  }

  /// <summary>
  /// The height of <paramref name="control"/> on <paramref name="screen"/>, once the page is <paramref name="ready"/> and
  /// still: the frame fits without scrolling (<see cref="Screens.CaptureAtAsync"/>), the control is wholly on screen and
  /// the corner bar covers nothing.
  /// </summary>
  private async Task<double> HeightAsync((string Name, int Width, int Height) screen, string step, string path, string control,
    Func<IPage, Task> ready, string theme, string? seatOf)
  {
    var height = 0.0;
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, step, path, async page =>
    {
      await ready(page);
      await page.EvaluateAsync("document.fonts.ready");
      await page.WaitForFunctionAsync(PhoneFitShould.Settled);
      await Assertions.Expect(page.Locator(control)).ToBeInViewportAsync(new() { Ratio = 1 });
      var corner = await page.EvaluateAsync<JsonElement>(FeedbackShould.Guard, FeedbackShould.Corner);
      corner.GetProperty("covered").EnumerateArray().Select(e => e.GetString())
        .Should().BeEmpty($"the corner bar covers nothing on {step} at {screen.Name}");
      height = (await page.Locator(control).BoundingBoxAsync())!.Height;
    }, [screen], theme, seatOf: seatOf);
    return height;
  }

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
        tricks: '[data-testid=tricks-line]', totals: '[data-testid=total-us], [data-testid=total-them]',
        race: '[data-testid=race-cell], [data-testid=race-flag], [data-testid=race-words]', status: '[data-testid=status]', mine: '[data-testid=my-badge]',
        hand: '[data-testid=hand] button[data-testid^=card-]', action: '.actions button', top: '[data-testid=first-to]',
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
      const trump = box('[data-testid=trump-mark] svg'), side = box('.side');
      const panelTrump = document.querySelector('[data-testid=panel-trump]');
      const panelTrumpCut = panelTrump ? [...panelTrump.querySelectorAll('*'), panelTrump].some(x => x.scrollWidth > x.clientWidth + 1) : false;
      return {
        handCard: box('[data-testid=hand] button[data-testid^=card-]').width,
        trickCard: box('.felt [data-testid=trick-area] .playing-card').width,
        trumpMark: trump ? trump.width : 0,
        feltWidth: felt.width,
        sideWidth: side ? side.width : 0,
        panelTrumpCut,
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
    var code = await NewGame.CreateAsync(api);
    var joined = await api.PostAsJsonAsync($"/api/games/{code}/players", new { name = "Alexandra", team = "NorthSouth" });
    joined.EnsureSuccessStatusCode();
    return (code, (await joined.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("playerId").GetInt32());
  }
}
