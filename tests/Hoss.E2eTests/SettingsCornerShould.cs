using System.Net.Http.Json;
using System.Text.Json;
using Hoss.Ui.Theme;

namespace Hoss.E2eTests;

/// <summary>
/// The sound and settings buttons in the top-right corner bar (Layout/CornerBar), with the feedback button: in the same
/// place on the landing page, the lobby and the table, at every size and in both themes (and dressed for Christmas),
/// covering nothing and adding no scroll; one tap mutes the sounds and the music, the gear opens the settings sheet
/// anywhere.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class SettingsCornerShould(HossAppFixture app)
{
  private static readonly string[] Themes = ["wood", "neon"];

  /// <summary>The three supported sizes, a short phone and a tablet held upright.</summary>
  private static readonly (string Name, int Width, int Height)[] Sizes =
    [.. Screens.Viewports, ("se-safari", 375, 553), ("ipad-mini", 744, 1133)];

  [Fact]
  public async Task SitInTheSamePlaceOnTheLandingPageTheLobbyAndTheTable()
  {
    var screens = await ScreensAsync();

    foreach (var theme in Themes)
      foreach (var (name, width, height) in Sizes)
      {
        var spots = new List<(string Screen, string Spot)>();
        foreach (var (screen, path, ready) in screens)
        {
          var at = $"{screen} at {name} {width}x{height} ({theme})";
          await using var context = await NewContextAsync(theme, width, height, path);
          var page = await context.NewPageAsync();
          await page.GotoAsync(path);
          await ready(page);
          spots.Add((screen, await AssertClearAsync(page, at)));
        }

        spots.Select(s => s.Spot).Distinct().Should().ContainSingle(
          $"the sound and settings buttons sit in one place on every screen at {name} {width}x{height} ({theme}): {string.Join("; ", spots)}");
      }
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task StayClearOfTheChristmasDecorations(string theme)
  {
    using var season = app.InSeason(Season.Christmas);
    var screens = await ScreensAsync();

    foreach (var (name, width, height) in Screens.Viewports)
      foreach (var (screen, path, ready) in screens)
      {
        await using var context = await NewContextAsync(theme, width, height, path);
        var page = await context.NewPageAsync();
        await page.GotoAsync(path);
        await ready(page);
        await AssertClearAsync(page, $"{screen} at {name} {width}x{height} ({theme}, Christmas)");
      }
  }

  [Fact]
  public async Task MuteFromTheLandingPageAndStayMutedInTheLobby()
  {
    using var api = app.Api();
    var (lobby, seated) = await LobbyAsync(api);
    await using var context = await NewContextAsync("wood", 390, 844, Lobby(lobby, seated));
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    var sound = page.Locator("[data-testid=sound-button]");
    await Assertions.Expect(sound).ToHaveAttributeAsync("aria-pressed", "true");

    await sound.ClickAsync();

    await Assertions.Expect(sound).ToHaveAttributeAsync("aria-pressed", "false");
    await page.WaitForFunctionAsync("() => JSON.parse(localStorage.getItem('hoss-settings')).sound === false");
    await page.GotoAsync(Lobby(lobby, seated));
    await page.Locator("[data-testid=lobby]").WaitForAsync();
    await Assertions.Expect(page.Locator("[data-testid=sound-button]")).ToHaveAttributeAsync("aria-pressed", "false");
    await page.ClickAsync("[data-testid=settings-button]");
    await Assertions.Expect(page.Locator("[data-testid=switch-sound]")).ToHaveAttributeAsync("aria-checked", "false");
  }

  [Fact]
  public async Task MuteTheMusicTooAndBringBackWhatWasOn()
  {
    await using var context = await NewContextAsync("wood", 390, 844, "/");
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    var sound = page.Locator("[data-testid=sound-button]");   // Sound and Music are both on by default

    await sound.ClickAsync();

    await Assertions.Expect(sound).ToHaveAttributeAsync("aria-pressed", "false");
    await page.WaitForFunctionAsync("() => { const s = JSON.parse(localStorage.getItem('hoss-settings')); return s.sound === false && s.music === false; }");
    await page.ClickAsync("[data-testid=settings-button]");
    await Assertions.Expect(page.Locator("[data-testid=switch-sound]")).ToHaveAttributeAsync("aria-checked", "false");
    await Assertions.Expect(page.Locator("[data-testid=switch-music]")).ToHaveAttributeAsync("aria-checked", "false");
    await page.ClickAsync("[data-testid=close-settings]");

    await sound.ClickAsync();

    await Assertions.Expect(sound).ToHaveAttributeAsync("aria-pressed", "true");
    await page.WaitForFunctionAsync("() => { const s = JSON.parse(localStorage.getItem('hoss-settings')); return s.sound === true && s.music === true; }");
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task OpenTheSettingsSheetOnTheLandingPageAndTheLobby(string theme)
  {
    using var api = app.Api();
    var (lobby, seated) = await LobbyAsync(api);

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"15-settings-landing-{theme}", "/", OpenAsync, theme);
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"15-settings-lobby-{theme}", Lobby(lobby, seated), async page =>
    {
      await page.Locator("[data-testid=lobby]").WaitForAsync();
      await OpenAsync(page);
    }, theme);
  }

  [Fact]
  public async Task PickTheThemeFromTheLobby()
  {
    using var api = app.Api();
    var (lobby, seated) = await LobbyAsync(api);
    await using var context = await NewContextAsync("wood", 1280, 800, Lobby(lobby, seated));
    var page = await context.NewPageAsync();
    await page.GotoAsync(Lobby(lobby, seated));
    await page.Locator("[data-testid=lobby]").WaitForAsync();

    await page.ClickAsync("[data-testid=settings-button]");
    await page.ClickAsync("[data-testid=theme-neon]");

    await page.WaitForFunctionAsync("() => localStorage.getItem('hoss-theme') === 'neon'");
    await Assertions.Expect(page.Locator("[data-testid=theme-neon]")).ToHaveAttributeAsync("aria-checked", "true");
  }

  /// <summary>
  /// On a desktop the gear is clicked, so the focus stays on it, outside the sheet: Escape still closes the sheet (its
  /// scrim no longer blocks the page) and the focus is back on the gear.
  /// </summary>
  [Fact]
  public async Task CloseTheSettingsSheetWithEscapeAndGiveTheFocusBackToTheGear()
  {
    await using var context = await NewContextAsync("wood", 1280, 800, "/");
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    var gear = page.Locator("[data-testid=settings-button]");
    var sheet = page.Locator("[data-testid=settings-sheet]");

    await gear.ClickAsync();
    await Assertions.Expect(sheet).ToBeVisibleAsync();
    await Assertions.Expect(sheet).ToBeFocusedAsync();   // it takes the focus a round trip after it shows (#263)
    await page.Keyboard.PressAsync("Escape");

    await Assertions.Expect(sheet).ToBeHiddenAsync();
    await Assertions.Expect(page.Locator("[data-testid=settings-scrim]")).ToBeHiddenAsync();
    await Assertions.Expect(gear).ToBeFocusedAsync();
  }

  /// <summary>The table's ⓘ opens the game info sheet the same way: Escape closes it and the focus is back on the ⓘ.</summary>
  [Fact]
  public async Task CloseTheGameInfoSheetWithEscapeAndGiveTheFocusBackToTheInfoButton()
  {
    using var api = app.Api();
    var (code, viewer) = await DesktopShould.IntoTheSecondTrickAsync(api);
    var table = $"/games/{code}/play?playerId={viewer}";
    await using var context = await NewContextAsync("wood", 1280, 800, table);
    var page = await context.NewPageAsync();
    await page.GotoAsync(table);
    await page.Locator("[data-testid=hand]").WaitForAsync();
    var info = page.Locator("[data-testid=game-info]");
    var sheet = page.Locator("[data-testid=game-info-sheet]");

    await info.ClickAsync();
    await Assertions.Expect(sheet).ToBeVisibleAsync();
    await Assertions.Expect(sheet).ToBeFocusedAsync();   // it takes the focus a round trip after it shows (#263)
    await page.Keyboard.PressAsync("Escape");

    await Assertions.Expect(sheet).ToBeHiddenAsync();
    await Assertions.Expect(info).ToBeFocusedAsync();
  }

  /// <summary>Opens the sheet from the gear; every switch and the theme are on screen, the sheet inside the viewport.</summary>
  private static async Task OpenAsync(IPage page)
  {
    await page.ClickAsync("[data-testid=settings-button]");
    var sheet = page.Locator("[data-testid=settings-sheet]");
    await Assertions.Expect(sheet).ToBeVisibleAsync();
    foreach (var id in new[] { "switch-sound", "switch-vibration", "switch-guided", "switch-reactions", "theme-wood", "theme-neon", "close-settings" })
      await Assertions.Expect(page.Locator($"[data-testid={id}]")).ToBeVisibleAsync();
    await page.WaitForFunctionAsync(Settled);
    var box = (await sheet.BoundingBoxAsync())!;
    (box.X >= 0 && box.Y >= -1 && box.X + box.Width <= page.ViewportSize!.Width + 1).Should().BeTrue("the sheet sits inside the screen");
  }

  /// <summary>
  /// The corner bar covers nothing, nothing covers it, it adds no scroll; the sound and settings buttons are 44px
  /// targets inside the screen. Returns where the two buttons are, to compare the screens.
  /// </summary>
  private static async Task<string> AssertClearAsync(IPage page, string at)
  {
    await page.EvaluateAsync("document.fonts.ready");
    var check = await page.EvaluateAsync<JsonElement>(FeedbackShould.Guard, FeedbackShould.Corner);
    check.GetProperty("missing").GetBoolean().Should().BeFalse($"{at} shows the corner bar");
    check.GetProperty("covered").EnumerateArray().Select(e => e.GetString()).Should().BeEmpty($"the corner bar covers nothing on {at}");
    check.GetProperty("onTop").GetBoolean().Should().BeTrue($"nothing covers the corner bar on {at}");
    check.GetProperty("inView").GetBoolean().Should().BeTrue($"the corner bar sits inside the screen on {at}");
    check.GetProperty("scrolls").GetBoolean().Should().BeFalse($"{at} does not scroll");

    var spots = new List<string>();
    foreach (var id in new[] { "sound-button", "settings-button" })
    {
      var box = (await page.Locator($"[data-testid={id}]").BoundingBoxAsync())!;
      box.Width.Should().BeGreaterThanOrEqualTo(44, $"the {id} is a 44px target on {at}");
      box.Height.Should().BeGreaterThanOrEqualTo(44, $"the {id} is a 44px target on {at}");
      var top = await page.EvaluateAsync<bool>(
        "id => { const r = document.querySelector(`[data-testid=${id}]`).getBoundingClientRect(); " +
        "return document.querySelector(`[data-testid=${id}]`).contains(document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2)); }", id);
      top.Should().BeTrue($"nothing covers the {id} on {at}");
      spots.Add($"{id} {Math.Round(box.X)},{Math.Round(box.Y)}");
    }

    return string.Join(" ", spots);
  }

  private async Task<IBrowserContext> NewContextAsync(string theme, int width, int height, string path)
  {
    var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = width, Height = height },
      ReducedMotion = ReducedMotion.Reduce,   // nothing moving under the bar while it is measured
    });
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
    await SeatBook.RememberIn(context, path);
    return context;
  }

  /// <summary>The landing page, a lobby with one player seated and a table in play, each with what to wait for.</summary>
  private async Task<(string Screen, string Path, Func<IPage, Task> Ready)[]> ScreensAsync()
  {
    using var api = app.Api();
    var (lobby, seated) = await LobbyAsync(api);
    var (code, viewer) = await DesktopShould.IntoTheSecondTrickAsync(api);
    return
    [
      ("landing", "/", p => p.Locator("[data-testid=play-friends]").WaitForAsync()),
      ("lobby", Lobby(lobby, seated), p => p.Locator("[data-testid=ready]").WaitForAsync()),
      ("table", $"/games/{code}/play?playerId={viewer}", p => p.Locator("[data-testid=hand]").WaitForAsync()),
    ];
  }

  private static string Lobby(int code, int playerId) => $"/games/{code}?playerId={playerId}";

  private static async Task<(int Code, int PlayerId)> LobbyAsync(HttpClient api)
  {
    var created = await api.PostAsync("/api/games", content: null);
    created.EnsureSuccessStatusCode();
    var code = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("gameId").GetInt32();
    var joined = await api.PostAsJsonAsync($"/api/games/{code}/players", new { name = "Alexandra", team = "NorthSouth" });
    joined.EnsureSuccessStatusCode();
    return (code, (await joined.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("playerId").GetInt32());
  }

  /// <summary>True once no finite animation (the sheet dropping in) is still running.</summary>
  private const string Settled =
    "() => document.getAnimations().every(a => a.playState !== 'running' || a.effect?.getComputedTiming().iterations === Infinity)";
}
