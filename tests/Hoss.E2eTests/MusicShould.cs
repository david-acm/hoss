using System.Net.Http.Json;
using System.Text.Json;
using Hoss.Ui.Theme;

namespace Hoss.E2eTests;

/// <summary>
/// The background music in a real browser: on by default, but nothing fetched or played before the player's first tap
/// (browsers require one); then it plays the theme's tune, loops it seamlessly, swaps it with the theme; turned off it
/// is remembered and nothing is fetched; remembered on it plays on the landing page too, fades out while the page is hidden and comes back (on a new AudioContext when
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
  private const string MusicOff = """{"sound":true,"vibration":true,"music":false}""";

  [Fact]
  public async Task PlayTheThemesTuneByDefaultFromTheFirstTapAndSwapItWithTheTheme()
  {
    using var api = app.Api();
    var (code, player) = await DealtAsync(api);

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, "60-music-on", $"/games/{code}/play?playerId={player}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=status]")).ToBeVisibleAsync();
      await page.EvaluateAsync(Hook);

      await page.ClickAsync("[data-testid=settings-button]");

      await Assertions.Expect(page.Locator("[data-testid=switch-music]")).ToHaveAttributeAsync("aria-checked", "true");
      await page.WaitForFunctionAsync(Playing("brass-rail-waltz"));
      (await page.EvaluateAsync<string?>("() => localStorage.getItem('hoss-settings')")).Should().BeNull("the default is not a choice");
      var loop = await page.EvaluateAsync<JsonElement>("() => __music.state()");
      (loop.GetProperty("loopEnd").GetDouble() - loop.GetProperty("loopStart").GetDouble()).Should().BeApproximately(32.75, 0.001);
      loop.GetProperty("duration").GetDouble().Should().BeApproximately(33.75, 0.05, "the file holds the loop and half a second of it either side");

      await page.ClickAsync("[data-testid=theme-neon]");

      await page.WaitForFunctionAsync(Playing("night-shift"));
    }, viewports: [Screens.Viewports[0]]);
  }

  [Fact]
  public async Task WaitForTheFirstTapBeforeFetchingOrPlaying()
  {
    // Every Playwright call that runs script in the page counts as a user gesture (EvaluateAsync, and a locator's wait
    // too: it polls the DOM by script), so nothing runs script in the page before the real tap. An init script notes
    // each trusted tap and each AudioContext made, and whether a tap came before it, and says on the console when the
    // page asks whether it has had a tap (hoss-music.js does, once it is asked for a tune; a console message is only
    // read, never evaluated).
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    await context.AddInitScriptAsync("""
      window.__tapped = false;
      window.__made = [];
      addEventListener('pointerdown', e => { if (e.isTrusted) window.__tapped = true; }, { capture: true });
      const Base = window.AudioContext;
      window.AudioContext = class extends Base { constructor(...args) { super(...args); window.__made.push(window.__tapped); } };
      const active = Object.getOwnPropertyDescriptor(UserActivation.prototype, 'hasBeenActive');
      Object.defineProperty(UserActivation.prototype, 'hasBeenActive', {
        configurable: true,
        get() { const value = active.get.call(this); console.log(`hoss-test: asked, tapped ${value}`); return value; },
      });
      """);
    var page = await context.NewPageAsync();
    var fetched = new List<string>();
    page.Request += (_, request) => { if (request.Url.Contains("/music/")) fetched.Add(request.Url); };
    var errors = new List<string>();
    page.PageError += (_, error) => errors.Add(error);
    var module = page.WaitForRequestAsync(request => request.Url.EndsWith("/hoss-music.js"));
    var asked = page.WaitForConsoleMessageAsync(new() { Predicate = message => message.Text.StartsWith("hoss-test: asked") });
    await page.GotoAsync("/");
    await module;   // Music is on by default: the page has loaded the module
    (await asked).Text.Should().Be("hoss-test: asked, tapped false", "the page asked for the tune before any tap");

    var beforeTap = fetched.ToList();
    await page.Mouse.ClickAsync(2, 2);

    await page.EvaluateAsync(Hook);
    await page.WaitForFunctionAsync(Playing("brass-rail-waltz"));
    beforeTap.Should().BeEmpty("nothing is fetched before the first tap");
    (await page.EvaluateAsync<bool[]>("() => window.__made")).Should().Equal([true], "one AudioContext, made by the first tap (browsers require one)");
    errors.Should().BeEmpty();
  }

  // The iPhone's ring/silent switch mutes only audio in an ambient session (Safari 17+: navigator.audioSession; the iOS
  // app's AVAudioSession is Ambient too, AmbientAudio.cs). The music has no <audio> element of its own: it plays through
  // the page's one AudioContext, made after the session is set to ambient. Chromium has no audioSession, so it is faked.
  [Fact]
  public async Task PlayThroughTheAmbientAudioSessionSoTheSilentSwitchMutesIt()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    await context.AddInitScriptAsync("""
      window.__audio = { made: 0, typeAtMake: null, media: 0 };
      const audioSession = { value: 'auto', get type() { return this.value; }, set type(v) { this.value = v; } };
      Object.defineProperty(Navigator.prototype, 'audioSession', { configurable: true, get: () => audioSession });
      const Base = window.AudioContext;
      window.AudioContext = class extends Base {
        constructor(...args) { super(...args); window.__audio.made++; window.__audio.typeAtMake = navigator.audioSession.type; }
      };
      const play = HTMLMediaElement.prototype.play;
      HTMLMediaElement.prototype.play = function (...args) { window.__audio.media++; return play.apply(this, args); };
      """);
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator("[data-testid=play-friends]").WaitForAsync();

    await page.Mouse.ClickAsync(2, 2);

    await page.EvaluateAsync(Hook);
    await page.WaitForFunctionAsync(Playing("brass-rail-waltz"));
    var audio = await page.EvaluateAsync<JsonElement>("() => window.__audio");
    audio.GetProperty("made").GetInt32().Should().Be(1, "the music and the cues share one context");
    audio.GetProperty("typeAtMake").GetString().Should().Be("ambient", "the session is ambient before the context is made");
    audio.GetProperty("media").GetInt32().Should().Be(0, "no media element, which could play past the silent switch");
  }

  [Fact]
  public async Task FetchNothingWhileMusicIsOff()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-settings', {JsonSerializer.Serialize(MusicOff)});");
    var page = await context.NewPageAsync();
    var fetched = new List<string>();
    page.Request += (_, request) => { if (request.Url.Contains("/music/")) fetched.Add(request.Url); };
    await page.GotoAsync("/");
    await page.Locator("[data-testid=play-friends]").WaitForAsync();
    await page.EvaluateAsync(Hook);

    await page.Mouse.ClickAsync(2, 2);

    (await page.EvaluateAsync<string?>("() => __music.state().track")).Should().BeNull();
    fetched.Should().BeEmpty("a player who turned the music off gets none, whatever the default");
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
