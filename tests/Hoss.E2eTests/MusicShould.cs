using System.Net.Http.Json;
using System.Text.Json;
using Hoss.Ui.Theme;

namespace Hoss.E2eTests;

/// <summary>
/// The background music in a real browser: off by default and nothing fetched; turned on in the settings sheet it
/// plays the theme's tune (after a tap, as browsers require), loops it seamlessly, swaps it with the theme, is
/// remembered and plays on the landing page too, fades out while the page is hidden and comes back (on a new AudioContext when
/// iOS left the old one stuck) and ducks under a cue; in season the
/// theme's carols, each played through and then another, shuffled.
/// hoss-music.js reports what it plays through <c>state()</c>, the hook these tests read.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class MusicShould(HossAppFixture app)
{
  private const string Hook = "async () => { window.__music = await import('./_content/Hoss.Ui/hoss-music.js'); }";

  private static string Playing(string tune) =>
    $"() => window.__music && __music.state().track === '{tune}' && __music.state().playing";

  private static readonly Dictionary<string, string> MusicOn = new() { ["hoss-settings"] = """{"sound":true,"vibration":true,"music":true}""" };

  [Fact]
  public async Task PlayTheThemesTuneOnceTurnedOnAndSwapItWithTheTheme()
  {
    using var api = app.Api();
    var (code, player) = await DealtAsync(api);

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, "60-music-on", $"/games/{code}/play?playerId={player}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=status]")).ToBeVisibleAsync();
      await page.EvaluateAsync(Hook);
      await page.ClickAsync("[data-testid=settings-button]");
      await Assertions.Expect(page.Locator("[data-testid=switch-music]")).ToHaveAttributeAsync("aria-checked", "false");

      await page.ClickAsync("[data-testid=switch-music]");

      await Assertions.Expect(page.Locator("[data-testid=switch-music]")).ToHaveAttributeAsync("aria-checked", "true");
      await page.WaitForFunctionAsync(Playing("brass-rail-waltz"));
      await page.WaitForFunctionAsync("() => JSON.parse(localStorage.getItem('hoss-settings')).music === true");
      var loop = await page.EvaluateAsync<JsonElement>("() => __music.state()");
      (loop.GetProperty("loopEnd").GetDouble() - loop.GetProperty("loopStart").GetDouble()).Should().BeApproximately(32.75, 0.001);
      loop.GetProperty("duration").GetDouble().Should().BeApproximately(33.75, 0.05, "the file holds the loop and half a second of it either side");

      await page.ClickAsync("[data-testid=theme-neon]");

      await page.WaitForFunctionAsync(Playing("night-shift"));
    }, viewports: [Screens.Viewports[0]]);
  }

  [Fact]
  public async Task FetchNothingWhileMusicIsOff()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    var fetched = new List<string>();
    page.Request += (_, request) => { if (request.Url.Contains("/music/")) fetched.Add(request.Url); };
    await page.GotoAsync("/");
    await page.Locator("[data-testid=play-friends]").WaitForAsync();
    await page.EvaluateAsync(Hook);

    await page.Mouse.ClickAsync(2, 2);

    (await page.EvaluateAsync<string?>("() => __music.state().track")).Should().BeNull();
    fetched.Should().BeEmpty("the music is fetched only once the player turns it on");
  }

  [Theory]
  [InlineData("wood", "brass-rail-waltz")]
  [InlineData("neon", "night-shift")]
  public async Task PlayOnTheLandingPageOnceRememberedAfterTheFirstTap(string theme, string tune)
  {
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"61-music-landing-{theme}", "/", async page =>
    {
      await page.Locator("[data-testid=play-friends]").WaitForAsync();
      await page.EvaluateAsync(Hook);

      await page.Mouse.ClickAsync(2, 2);

      await page.WaitForFunctionAsync(Playing(tune));
    }, viewports: [Screens.Viewports[0]], theme: theme, storage: MusicOn);
  }

  [Fact]
  public async Task FadeOutWhileThePageIsHiddenAndComeBack()
  {
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, "62-music-hidden", "/", async page =>
    {
      await page.Locator("[data-testid=play-friends]").WaitForAsync();
      await page.EvaluateAsync(Hook);
      await page.Mouse.ClickAsync(2, 2);
      await page.WaitForFunctionAsync(Playing("brass-rail-waltz"));

      await page.EvaluateAsync(Hidden(true));
      await page.WaitForFunctionAsync("() => __music.state().track === null");

      await page.EvaluateAsync(Hidden(false));
      await page.WaitForFunctionAsync(Playing("brass-rail-waltz"));
    }, viewports: [Screens.Viewports[0]], storage: MusicOn);
  }

  // iOS: back from the background, WebKit can leave the app's AudioContext stuck (interrupted for good, a resume that
  // never settles) or report it running with its clock stopped. Either way the music never came back until the app was
  // restarted. Chromium does neither, so these tests do it to the context while the page is hidden.
  [Theory]
  [InlineData("stuck", "async () => { const ctx = __fx.audioContext(); window.__old = ctx; await ctx.suspend(); ctx.resume = () => new Promise(() => {}); }")]
  [InlineData("frozen", "() => { const ctx = __fx.audioContext(); window.__old = ctx; const at = ctx.currentTime; Object.defineProperty(ctx, 'currentTime', { get: () => at }); }")]
  public async Task ComeBackAfterTheAppWasInTheBackgroundEvenWhenItsAudioIsLeftStuck(string how, string breakIt)
  {
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"65-music-back-{how}", "/", async page =>
    {
      await page.Locator("[data-testid=play-friends]").WaitForAsync();
      await page.EvaluateAsync(Hook);
      await page.EvaluateAsync("async () => { window.__fx = await import('./_content/Hoss.Ui/hoss-feedback.js'); }");
      await page.Mouse.ClickAsync(2, 2);
      await page.WaitForFunctionAsync(Playing("brass-rail-waltz"));
      await page.EvaluateAsync(Hidden(true));
      await page.WaitForFunctionAsync("() => __music.state().track === null");

      await page.EvaluateAsync(breakIt);
      await page.EvaluateAsync(Hidden(false));
      await page.Mouse.ClickAsync(2, 2);   // iOS lets a new context start only from a tap

      // On a new context: the stuck one is replaced (a frozen one may even have started the tune again first).
      await page.WaitForFunctionAsync($"() => __fx.audioContext() !== window.__old && ({Playing("brass-rail-waltz")[6..]})", null, new() { Timeout = 10_000 });
    }, viewports: [Screens.Viewports[0]], storage: MusicOn);
  }

  [Fact]
  public async Task DuckUnderACue()
  {
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, "63-music-duck", "/", async page =>
    {
      await page.Locator("[data-testid=play-friends]").WaitForAsync();
      await page.EvaluateAsync(Hook);
      await page.EvaluateAsync("async () => { window.__fx = await import('./_content/Hoss.Ui/hoss-feedback.js'); __fx.want(true); }");
      await page.Mouse.ClickAsync(2, 2);
      await page.WaitForFunctionAsync(Playing("brass-rail-waltz"));
      (await page.EvaluateAsync<double>("() => __music.state().duck")).Should().Be(1);

      await page.EvaluateAsync("() => __fx.sound('turn', 'wood')");

      await page.WaitForFunctionAsync("() => __music.state().duck < 0.6");
      await page.WaitForFunctionAsync("() => __music.state().duck > 0.95");
    }, viewports: [Screens.Viewports[0]], storage: MusicOn);
  }

  [Fact]
  public async Task PlayTheThemesCarolsOneAfterAnotherInARandomOrderInSeason()
  {
    using var season = app.InSeason(Season.Christmas);
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, "64-music-carols", "/", async page =>
    {
      await page.Locator("[data-testid=play-friends]").WaitForAsync();
      await page.EvaluateAsync(Hook);
      await page.EvaluateAsync("() => __music.seed(7)");   // a fixed shuffle: the test never draws Math.random
      await page.Mouse.ClickAsync(2, 2);

      var played = new List<string>();
      for (var i = 0; i < 7; i++)
      {
        if (i > 0)
          await page.EvaluateAsync("() => __music.next()");   // what the end of a carol does, without waiting a minute
        var previous = played.LastOrDefault() ?? "";
        await page.WaitForFunctionAsync($"() => __music.state().playing && __music.state().track !== '{previous}' && __music.state().track?.endsWith('-folk')");
        var state = await page.EvaluateAsync<JsonElement>("() => __music.state()");
        state.GetProperty("playlist").GetString().Should().Be("christmas-folk");
        state.GetProperty("loop").GetBoolean().Should().BeFalse("a carol is played through, then the next");
        played.Add(state.GetProperty("track").GetString()!);
      }

      string[] carols = ["silent-night-folk", "deck-the-halls-folk", "jingle-bells-folk"];
      played.Take(3).Should().BeEquivalentTo(carols, "each round plays all three");
      played.Skip(3).Take(3).Should().BeEquivalentTo(carols, "and is shuffled again");
      played.Zip(played.Skip(1)).Should().OnlyContain(pair => pair.First != pair.Second, "never the same carol twice in a row");
    }, viewports: [Screens.Viewports[0]], storage: MusicOn);
  }

  // document.hidden as the page sees it, then the event a browser sends when it changes.
  private static string Hidden(bool hidden) =>
    $"() => {{ Object.defineProperty(document, 'hidden', {{ configurable: true, get: () => {(hidden ? "true" : "false")} }}); document.dispatchEvent(new Event('visibilitychange')); }}";

  private static async Task<(int Code, int Player)> DealtAsync(HttpClient api)
  {
    var code = (await ReadAsync(await api.PostAsync("/api/games", content: null))).GetProperty("gameId").GetInt32();
    var bySeat = new Dictionary<int, int>();
    foreach (var (name, team) in new[] { ("Alice", "NorthSouth"), ("Bob", "EastWest"), ("Carol", "NorthSouth"), ("Dave", "EastWest") })
    {
      var joined = await ReadAsync(await api.PostAsJsonAsync($"/api/games/{code}/players", new { name, team }));
      bySeat[joined.GetProperty("seat").GetInt32()] = joined.GetProperty("playerId").GetInt32();
    }
    foreach (var id in bySeat.Values)
      (await api.PostAsync($"/api/games/{code}/players/{id}/ready", content: null)).EnsureSuccessStatusCode();
    var dealer = (await ReadAsync(await api.GetAsync($"/api/games/{code}"))).GetProperty("dealer").GetInt32();
    (await api.PostAsJsonAsync($"/api/games/{code}/hands", new { playerId = bySeat[dealer] })).EnsureSuccessStatusCode();
    return (code, bySeat[(dealer + 1) % 4]);
  }

  private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
  {
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadFromJsonAsync<JsonElement>();
  }
}
