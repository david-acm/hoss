using System.Text.Json;

namespace Hoss.E2eTests;

/// <summary>
/// Each theme's own sounds (wwwroot/hoss-feedback.js) in a real browser: the wooden table plays wood, brass and plucked
/// strings, neon plays chiptune, chosen by the theme each cue is sent with. Every cue of both sets is rendered in an
/// OfflineAudioContext: it sounds, dies away within the span it reports, stays as loud as the cue it replaced (within
/// 2 dB) and differs between the themes, card sounds aside. Music (hoss-music.js) shares the module's AudioContext and
/// hears of each cue through onCue. What each change of the table sends is the bUnit SoundAndVibrationShould's.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class ThemeSoundsShould(HossAppFixture app)
{
  private static readonly string[] Cues =
    ["deal", "card", "collect", "bid", "count", "turn", "success", "fail", "hoss", "successbig", "failbig", "fanfare", "fall"];

  private static readonly string[] CardSounds = ["deal", "card", "collect"];

  // The loudest 50 ms of each cue before the theme sets (main at 6d519ae, through the module's master gain and
  // low-pass), in dBFS: wood's triangle beeps and neon's filtered square ones.
  private static readonly Dictionary<string, Dictionary<string, double>> Before = new()
  {
    ["wood"] = new()
    {
      ["deal"] = -50.07, ["card"] = -37.85, ["collect"] = -49.52, ["bid"] = -37.93, ["count"] = -35.77, ["turn"] = -39.24,
      ["success"] = -33.85, ["fail"] = -34.88, ["hoss"] = -36.91, ["successbig"] = -34.0, ["failbig"] = -33.78,
      ["fanfare"] = -31.72, ["fall"] = -34.13,
    },
    ["neon"] = new()
    {
      ["deal"] = -49.49, ["card"] = -37.72, ["collect"] = -49.44, ["bid"] = -40.67, ["count"] = -35.77, ["turn"] = -42.1,
      ["success"] = -36.75, ["fail"] = -37.92, ["hoss"] = -39.68, ["successbig"] = -36.91, ["failbig"] = -36.91,
      ["fanfare"] = -34.51, ["fall"] = -37.2,
    },
  };

  // Renders one cue of one theme 50 ms into a 2.5 s OfflineAudioContext, through the module's own output, and measures it.
  private const string Measure = """
    async () => {
      const fx = await import('./_content/Hoss.Ui/hoss-feedback.js');
      const rate = 48000, start = 0.05;
      window.__render = async (theme, name) => {
        const ctx = new OfflineAudioContext(1, rate * 2.5, rate);
        fx.cueSets(ctx, fx.output(ctx))[theme][name](start);
        return (await ctx.startRendering()).getChannelData(0);
      };
      window.__measure = async (theme, name) => {
        const data = await __render(theme, name);
        let peak = 0, nan = false, before = 0;
        data.forEach((v, i) => {
          if (Number.isNaN(v)) nan = true;
          peak = Math.max(peak, Math.abs(v));
          if (i < start * rate) before = Math.max(before, Math.abs(v));
        });
        const window50 = rate * 0.05;
        let loudest = 0;
        for (let i = 0; i + window50 <= data.length; i += window50 / 2) {
          let sum = 0;
          for (let j = i; j < i + window50; j++) sum += data[j] * data[j];
          loudest = Math.max(loudest, Math.sqrt(sum / window50));
        }
        const end = Math.round((start + fx.spans[theme][name]) * rate);
        let after = 0;
        for (let i = end; i < data.length; i++) after = Math.max(after, Math.abs(data[i]));
        return { peak, nan, before, after, loudDb: 20 * Math.log10(loudest) };
      };
      window.__differ = async name => {
        const [wood, neon] = [await __render('wood', name), await __render('neon', name)];
        let apart = 0, size = 0;
        for (let i = 0; i < wood.length; i++) {
          apart += Math.abs(wood[i] - neon[i]);
          size += Math.abs(wood[i]);
        }
        return apart / size;
      };
    }
    """;

  private sealed record Measured(double Peak, bool Nan, double Before, double After, double LoudDb);

  private async Task<IPage> OpenAsync(IBrowserContext context)
  {
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator("[data-testid=play-friends]").WaitForAsync();
    return page;
  }

  private static async Task<Measured> MeasureAsync(IPage page, string theme, string cue)
  {
    var json = await page.EvaluateAsync<JsonElement>("([t, n]) => __measure(t, n)", new[] { theme, cue });
    return new Measured(
      json.GetProperty("peak").GetDouble(), json.GetProperty("nan").GetBoolean(), json.GetProperty("before").GetDouble(),
      json.GetProperty("after").GetDouble(), json.GetProperty("loudDb").GetDouble());
  }

  [Theory]
  [InlineData("wood", "wood")]
  [InlineData("neon", "neon")]
  [InlineData("chalk", "wood")]
  public async Task PlayTheCueSetOfTheThemeItIsSentWith(string theme, string played)
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);
    await page.EvaluateAsync("""
      async () => {
        window.__fx = await import('./_content/Hoss.Ui/hoss-feedback.js');
        window.__heard = [];
        __fx.onCue(cue => __heard.push(cue));
        __fx.want(true);
      }
      """);
    await page.Mouse.ClickAsync(2, 2);

    await page.EvaluateAsync("t => __fx.play([{ sound: 'turn', at: 0 }, { sound: 'count', at: 200 }], [], t)", theme);

    var heard = await page.EvaluateAsync<JsonElement>("() => __heard");
    heard.EnumerateArray().Select(c => (c.GetProperty("sound").GetString(), c.GetProperty("theme").GetString()))
      .Should().Equal(("turn", played), ("count", played));
    var turn = heard[0];
    var count = heard[1];
    (count.GetProperty("start").GetDouble() - turn.GetProperty("start").GetDouble()).Should().BeApproximately(0.2, 0.05, "each cue keeps its time");
    turn.GetProperty("end").GetDouble().Should().BeGreaterThan(turn.GetProperty("start").GetDouble());
  }

  [Fact]
  public async Task FollowTheThemeFromOneCueToTheNext()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);
    await page.EvaluateAsync("""
      async () => {
        window.__fx = await import('./_content/Hoss.Ui/hoss-feedback.js');
        window.__heard = [];
        __fx.onCue(cue => __heard.push(cue.theme));
        __fx.want(true);
      }
      """);
    await page.Mouse.ClickAsync(2, 2);

    await page.EvaluateAsync("() => { __fx.play([{ sound: 'bid', at: 0 }], [], 'wood'); __fx.play([{ sound: 'bid', at: 0 }], [], 'neon'); __fx.play([{ sound: 'bid', at: 0 }], [], 'wood'); }");

    (await page.EvaluateAsync<string[]>("() => __heard")).Should().Equal("wood", "neon", "wood");
  }

  [Fact]
  public async Task ShareOneAudioContextWithTheMusic()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    await context.AddInitScriptAsync("""
      window.__made = 0;
      const Base = window.AudioContext;
      window.AudioContext = class extends Base { constructor(...args) { super(...args); window.__made++; } };
      """);
    var page = await OpenAsync(context);   // Music is on by default
    await page.Mouse.ClickAsync(2, 2);
    await page.EvaluateAsync("async () => { window.__fx = await import('./_content/Hoss.Ui/hoss-feedback.js'); window.__music = await import('./_content/Hoss.Ui/hoss-music.js'); }");
    await page.WaitForFunctionAsync("() => __music.state().playing");
    (await page.EvaluateAsync<bool>("() => __fx.audioContext(true) instanceof AudioContext")).Should().BeTrue();
    await page.EvaluateAsync("() => { __fx.want(true); __fx.sound('turn', 'wood'); }");

    (await page.EvaluateAsync<bool>("() => __fx.audioContext() === __fx.audioContext(true)")).Should().BeTrue();
    (await page.EvaluateAsync<int>("() => window.__made")).Should().Be(1, "the cues and the music share one context");
  }

  [Fact]
  public async Task StopTellingACueListenerOnceItUnsubscribes()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);
    await page.EvaluateAsync("""
      async () => {
        window.__fx = await import('./_content/Hoss.Ui/hoss-feedback.js');
        window.__heard = 0;
        window.__stop = __fx.onCue(() => { __heard++; });
        __fx.onCue(() => { throw new Error('a listener that fails'); });
        __fx.want(true);
      }
      """);
    await page.Mouse.ClickAsync(2, 2);

    await page.EvaluateAsync("() => { __fx.sound('bid', 'neon'); __stop(); __fx.sound('bid', 'neon'); }");

    (await page.EvaluateAsync<int>("() => __heard")).Should().Be(1);
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task RenderEveryCueAudiblyAndLetItDieAwayWithinItsSpan(string theme)
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);
    await page.EvaluateAsync(Measure);

    foreach (var cue in Cues)
    {
      var m = await MeasureAsync(page, theme, cue);

      m.Nan.Should().BeFalse($"{theme} {cue} has no broken samples");
      m.Peak.Should().BeInRange(0.005, 0.3, $"{theme} {cue} sounds, softly");
      m.Before.Should().BeLessThan(0.0005, $"{theme} {cue} starts at its time");
      m.After.Should().BeLessThan(m.Peak * 0.02, $"{theme} {cue} has died away by the end onCue reports");
    }
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task KeepEveryCueAsLoudAsTheOneItReplaced(string theme)
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);
    await page.EvaluateAsync(Measure);

    foreach (var cue in Cues)
      (await MeasureAsync(page, theme, cue)).LoudDb.Should().BeApproximately(Before[theme][cue], 2.0, $"{theme} {cue} keeps its loudness");
  }

  /// <summary>The right bar's slam: a stronger card landing, its own instrument per theme, still soft and short.</summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task SlamTheRightBarDownLouderThanACardLands(string theme)
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);
    await page.EvaluateAsync(Measure);

    var slam = await MeasureAsync(page, theme, "slam");
    var card = await MeasureAsync(page, theme, "card");

    slam.Nan.Should().BeFalse();
    slam.Peak.Should().BeInRange(0.005, 0.3, "it sounds, softly");
    slam.Before.Should().BeLessThan(0.0005, "it starts at its time");
    slam.After.Should().BeLessThan(slam.Peak * 0.02, "it has died away by the end onCue reports");
    slam.LoudDb.Should().BeInRange(card.LoudDb + 3, card.LoudDb + 8, "a thump well above a card, never a blast");
    (await page.EvaluateAsync<double>("n => __differ(n)", "slam")).Should().BeGreaterThan(0.5, "each theme slams in its own style");
  }

  /// <summary>
  /// The heartbeat that beats under the muffled music (issue 372): a low lub-dub about as loud as a card landing, never
  /// much above it, so it beats on without taking over the table's sounds; heard and short in both themes.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task BeatTheHeartbeatSoftlyUnderACard(string theme)
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);
    await page.EvaluateAsync(Measure);

    var heartbeat = await MeasureAsync(page, theme, "heartbeat");
    var card = await MeasureAsync(page, theme, "card");

    heartbeat.Nan.Should().BeFalse();
    heartbeat.Peak.Should().BeInRange(0.005, 0.3, "it sounds, softly");
    heartbeat.Before.Should().BeLessThan(0.0005, "it starts at its time");
    heartbeat.After.Should().BeLessThan(heartbeat.Peak * 0.02, "it has died away by the end onCue reports, before the next beat");
    heartbeat.LoudDb.Should().BeInRange(card.LoudDb - 6, card.LoudDb + 2, "about a card landing: it beats on and on");
  }

  /// <summary>
  /// The flatline that sounds as a hand on the line is lost (issue 372): one held tone in place of the loss's sound,
  /// no louder than the sound it replaces, held on and then gone by the end onCue reports; the same in both themes.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task HoldTheFlatlineNoLouderThanTheLossItReplaces(string theme)
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);
    await page.EvaluateAsync(Measure);

    var flatline = await MeasureAsync(page, theme, "flatline");
    var fail = await MeasureAsync(page, theme, "failbig");
    var card = await MeasureAsync(page, theme, "card");

    flatline.Nan.Should().BeFalse();
    flatline.Peak.Should().BeInRange(0.005, 0.3, "it sounds, softly");
    flatline.Before.Should().BeLessThan(0.0005, "it starts at its time");
    flatline.After.Should().BeLessThan(flatline.Peak * 0.02, "it has died away by the end onCue reports");
    flatline.LoudDb.Should().BeLessThanOrEqualTo(fail.LoudDb + 1, "never louder than the loss it replaces");
    flatline.LoudDb.Should().BeGreaterThan(card.LoudDb - 6, "and still heard over the table");
  }

  [Fact]
  public async Task SoundDifferentOnTheWoodenTableAndOnNeon()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);
    await page.EvaluateAsync(Measure);

    foreach (var cue in Cues.Except(CardSounds))
      (await page.EvaluateAsync<double>("n => __differ(n)", cue)).Should().BeGreaterThan(0.5, $"{cue} is its own instrument in each theme");
  }
}
