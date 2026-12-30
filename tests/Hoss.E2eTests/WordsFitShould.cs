using System.Net.Http.Json;
using Hoss.Features.GetFeatures;
using Hoss.Features.JoinGame;
using static Hoss.E2eTests.SummaryShould;

namespace Hoss.E2eTests;

/// <summary>
/// Two places where words met something else (found in the App Store screenshots of 1.0.2): the lobby's INVITE and COPY
/// LINK side by side, whose Spanish label ran to its button's edges, and SEE THE HANDS under the hand summary, which read
/// through to the dimmed race bar behind it. Measured in both languages and both themes on every iPhone width the app
/// supports (iOS 15: from the first iPhone SE's 320×568) and on the iPad, the smallest and the largest.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class WordsFitShould(HossAppFixture app)
{
  private static readonly (string Name, int Width, int Height)[] Sizes =
  [
    ("iphone-se-1", 320, 568),
    ("iphone-se-3", 375, 667),
    ("iphone-mini", 375, 812),
    ("iphone-15", 393, 852),
    ("iphone-11", 414, 896),
    ("iphone-plus", 428, 926),
    ("iphone-pro-max", 440, 956),
    ("ipad-mini", 744, 1133),
    ("ipad-13", 1032, 1376),
  ];

  /// <summary>The browser has a share sheet, as the app and every iPhone do, so INVITE shows beside COPY LINK.</summary>
  private const string HasShareSheet = "navigator.share = () => Promise.resolve();";

  /// <summary>The least room (px) a label and its icon keep from the inside of the button's border.</summary>
  private const int Air = 4;

  // Every button of the row whose icon or words come closer than `air` to the inside of its border, that breaks a word or
  // takes a third line, or that leaves the row.
  private const string InviteProblems = """
    air => {
      const out = [], row = document.querySelector('.invite-links').getBoundingClientRect();
      for (const b of document.querySelectorAll('.invite-links button')) {
        const r = b.getBoundingClientRect(), border = parseFloat(getComputedStyle(b).borderLeftWidth), name = b.textContent.trim();
        const range = document.createRange();
        range.selectNodeContents(b);
        const parts = [...range.getClientRects()].filter(p => p.width > 1);
        const near = [Math.min(...parts.map(p => p.left)) - r.left, r.right - Math.max(...parts.map(p => p.right)),
          Math.min(...parts.map(p => p.top)) - r.top, r.bottom - Math.max(...parts.map(p => p.bottom))].map(d => d - border);
        if (near[0] < air || near[1] < air) out.push(`"${name}" has ${near[0].toFixed(1)}px and ${near[1].toFixed(1)}px beside it`);
        if (near[2] < 0 || near[3] < 0) out.push(`"${name}" is taller than its button`);
        const text = [...b.childNodes].find(n => n.nodeType === Node.TEXT_NODE && n.textContent.trim());
        const lines = m => { range.setStart(text, m.index); range.setEnd(text, m.index + m[0].length); return [...range.getClientRects()].map(l => Math.round(l.top)); };
        const words = [...text.textContent.matchAll(/\S+/g)].map(lines);
        if (words.some(w => new Set(w).size > 1)) out.push(`"${name}" breaks inside a word`);
        if (new Set(words.flat()).size > 2) out.push(`"${name}" takes more than two lines`);
        if (r.left < row.left - 1 || r.right > row.right + 1) out.push(`"${name}" leaves the row`);
      }
      return out;
    }
    """;

  // The line under the buttons that suggests a call first: inside the code's panel, on two lines at most.
  private const string CallFirstProblems = """
    () => {
      const out = [], e = document.querySelector('[data-testid=call-first]'), panel = e.closest('.code-panel').getBoundingClientRect();
      const range = document.createRange();
      range.selectNodeContents(e);
      const lines = [...range.getClientRects()].filter(r => r.width > 1), name = e.textContent.trim();
      if (new Set(lines.map(r => Math.round(r.top))).size > 2) out.push(`"${name}" takes more than two lines`);
      if (lines.some(r => r.left < panel.left || r.right > panel.right || r.bottom > panel.bottom)) out.push(`"${name}" leaves the code's panel`);
      return out;
    }
    """;

  // The quiet words under the summary's button (the cool-down's note, SEE THE HANDS) stand on a solid background of
  // their own, and the felt's score, which the summary says itself, doesn't show around them.
  private const string SummaryProblems = """
    () => {
      const out = [], solid = e => { const c = getComputedStyle(e).backgroundColor.match(/[\d.]+/g).map(Number); return c.length === 3 || c[3] === 1; };
      for (const e of document.querySelectorAll('[data-testid=see-hands], [data-testid=summary-cooldown] .note')) {
        const name = e.textContent.trim(), r = e.getBoundingClientRect(), range = document.createRange();
        range.selectNodeContents(e);
        const words = range.getBoundingClientRect();
        if (!solid(e)) out.push(`the table shows through "${name}"`);
        if (words.left < r.left || words.right > r.right || words.top < r.top || words.bottom > r.bottom) out.push(`"${name}" leaves its background`);
        if (r.left < 0 || r.right > innerWidth || r.bottom > innerHeight) out.push(`"${name}" leaves the screen`);
      }
      for (const e of document.querySelectorAll('[data-testid=trick-race], [data-testid=total-us], [data-testid=total-them]'))
        if (e.checkVisibility({ visibilityProperty: true })) out.push(`${e.dataset.testid} shows behind the summary`);
      return out;
    }
    """;

  private const string Scrolls = """
    () => {
      const e = document.documentElement;
      return e.scrollHeight > innerHeight || e.scrollWidth > innerWidth ? `the page scrolls (${e.scrollWidth}x${e.scrollHeight})` : null;
    }
    """;

  public static TheoryData<string, string> Looks => new()
  {
    { "en", "wood" }, { "en", "neon" }, { "es", "wood" }, { "es", "neon" },
  };

  [Theory]
  [MemberData(nameof(Looks))]
  public async Task KeepInviteAndCopyLinkInsideTheirButtons(string language, string theme)
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);
    using var api = app.Api();
    var code = await CreateGameAsync(api);
    var me = await ReadAsync<JoinGameResponse>(await api.PostAsJsonAsync($"/api/games/{code}/players", new { name = "Ana", team = "NorthSouth" }));

    await CaptureAsync("invite", language, theme, $"/games/{code}?playerId={me.PlayerId}", async page =>
    {
      var es = language == "es";
      await Assertions.Expect(page.Locator("[data-testid=invite]")).ToHaveTextAsync(es ? "INVITAR" : "INVITE");
      await Assertions.Expect(page.Locator("[data-testid=copy-link]")).ToHaveTextAsync(es ? "COPIAR ENLACE" : "COPY LINK");
      await Assertions.Expect(page.Locator("[data-testid=call-first]")).ToBeVisibleAsync();
      return [.. await page.EvaluateAsync<string[]>(InviteProblems, Air), .. await page.EvaluateAsync<string[]>(CallFirstProblems)];
    });
  }

  [Theory]
  [MemberData(nameof(Looks))]
  public async Task KeepTheTableFromShowingThroughSeeTheHands(string language, string theme)
  {
    using var flags = await app.WithFlagsAsync(HossFeatures.SeeTheHands, HossFeatures.Spanish);
    using var api = app.Api();
    var code = await CreateGameAsync(api);
    var ids = new Dictionary<int, int>();
    foreach (var (name, team) in new[] { ("Ana", "NorthSouth"), ("Ben", "EastWest"), ("Cy", "NorthSouth"), ("Dee", "EastWest") })
    {
      var joined = await ReadAsync<JoinGameResponse>(await api.PostAsJsonAsync($"/api/games/{code}/players", new { name, team }));
      ids[joined.Seat] = joined.PlayerId;
    }

    foreach (var id in ids.Values)
      (await api.PostAsync($"/api/games/{code}/players/{id}/ready", null)).EnsureSuccessStatusCode();
    await PlayHandAsync(api, code, ids);

    await CaptureAsync("see-hands", language, theme, $"/games/{code}/play?playerId={ids[0]}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=see-hands]")).ToHaveTextAsync(language == "es" ? "VER LAS CARTAS" : "SEE THE HANDS");
      return await page.EvaluateAsync<string[]>(SummaryProblems);
    });
  }

  /// <summary>The fullest lobby: someone new, with the name field and both JOIN buttons under the invite.</summary>
  [Theory]
  [MemberData(nameof(Looks))]
  public async Task KeepTheLobbyOfSomeoneNewOnOneScreen(string language, string theme)
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);
    using var api = app.Api();
    var code = await CreateGameAsync(api);
    await ReadAsync<JoinGameResponse>(await api.PostAsJsonAsync($"/api/games/{code}/players", new { name = "Ana", team = "NorthSouth" }));

    await CaptureAsync("invite-joining", language, theme, $"/games/{code}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=invite]")).ToBeVisibleAsync();
      await Assertions.Expect(page.Locator("[data-testid=join-EastWest]")).ToBeVisibleAsync();
      return await page.EvaluateAsync<string[]>(InviteProblems, Air);
    });
  }

  /// <summary>A frame of the page at every size, then every problem at any of them in one message.</summary>
  private async Task CaptureAsync(string step, string language, string theme, string path, Func<IPage, Task<string[]>> problemsOf)
  {
    Directory.CreateDirectory(Screens.Directory);
    var found = new List<string>();
    foreach (var (name, width, height) in Sizes)
    {
      await using var context = await app.Browser.NewContextAsync(new()
      {
        BaseURL = app.BaseUrl,
        ViewportSize = new() { Width = width, Height = height },
        HasTouch = true,
        ReducedMotion = ReducedMotion.Reduce,
      });
      await SeatBook.RememberIn(context, path);
      await context.AddInitScriptAsync(HasShareSheet);
      await context.AddInitScriptAsync($$"""localStorage.setItem('hoss-theme', '{{theme}}'); localStorage.setItem('hoss-settings', '{"language":"{{language}}"}');""");
      var page = await context.NewPageAsync();
      await page.GotoAsync(path);
      await page.EvaluateAsync("document.fonts.ready");
      var problems = await problemsOf(page);
      await page.ScreenshotAsync(new() { Path = Path.Join(Screens.Directory, $"fit-{step}-{language}-{theme}-{name}.png"), Animations = ScreenshotAnimations.Disabled });
      found.AddRange(problems.Select(p => $"{name} {width}x{height}: {p}"));
      if (await page.EvaluateAsync<string?>(Scrolls) is { } scrolls)
        found.Add($"{name} {width}x{height}: {scrolls}");
    }

    string.Join(Environment.NewLine, found).Should().BeEmpty($"{step} fits every size ({theme}, {language})");
  }
}
