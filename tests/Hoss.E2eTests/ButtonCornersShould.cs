using System.Net.Http.Json;
using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.E2eTests;

/// <summary>
/// Nothing a button paints reaches past its rounded corners: on every screen (landing, its sheets and dialogs, the lobby,
/// the table at each stage, the hand summary, the won screen), in both themes, on a phone (device scale 3, as an
/// iPhone draws it) and on a large desktop (where the chrome is zoomed). Each button, tile, pill and boxed text field is
/// photographed as it is and with it alone made invisible (its own outer shadow and focus ring off in both); a pixel
/// that differs between the two inside the button's box but outside its rounded corner is the button's paint
/// (a fill, a texture, an inner layer, a pseudo-element, a MudBlazor child) overflowing its rounded border. A third
/// photograph, taken again as it is, drops pixels that moved on their own (falling snow, a card landing).
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class ButtonCornersShould(HossAppFixture app)
{
  private static readonly (string Name, int Width, int Height, float Scale)[] Sizes =
    [("phone", 390, 844, 3), ("large", 1920, 1080, 1)];

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task ClipTheLandingPageButtonsAndFieldsToTheirCorners(string theme)
  {
    using var api = app.Api();
    var (code, ids) = await SeatAsync(api);
    var resume = new Dictionary<string, string> { ["hoss-seat"] = SeatBook.Stored(code, ids[0]) };

    await CheckAsync(theme, "landing", "/", Landing);
    await CheckAsync(theme, "landing, joining by code", "/", async page =>
    {
      await Landing(page);
      await page.ClickAsync("[data-testid=show-join]");
      await page.Locator("[data-testid=join-by-code]").WaitForAsync();
    });
    await CheckAsync(theme, "landing, back to your game", "/", page => page.Locator("[data-testid=resume-strip]").WaitForAsync(), resume);
    await CheckAsync(theme, "bot level sheet", "/", async page =>
    {
      await Landing(page);
      await page.Locator("input").First.FillAsync("Ann");
      await page.ClickAsync("[data-testid=play-bots]");
      await page.Locator("[data-testid=bot-level-sheet]").WaitForAsync();
    });
    await CheckAsync(theme, "settings sheet", "/", async page =>
    {
      await Landing(page);
      await page.ClickAsync("[data-testid=settings-button]");
      await page.Locator("[data-testid=settings-sheet]").WaitForAsync();
    });
    await CheckAsync(theme, "what's new sheet", "/", async page =>
    {
      await Landing(page);
      await page.ClickAsync("[data-testid=whats-new-open]");
      await page.Locator("[data-testid=whats-new-sheet]").WaitForAsync();
    });
    await CheckAsync(theme, "feedback dialog", "/", async page =>
    {
      await Landing(page);
      await page.ClickAsync("[data-testid=feedback-button]");
      await page.Locator("[data-testid=feedback-dialog]").WaitForAsync();
    });
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task ClipTheLobbyButtonsAndFieldsToTheirCorners(string theme)
  {
    using var api = app.Api();
    var created = await PostAsync(api, "/api/games", null);
    var code = created.GetProperty("gameId").GetInt32();
    var seated = (await PostAsync(api, $"/api/games/{code}/players", new { name = "Alexandra", team = "NorthSouth" })).GetProperty("playerId").GetInt32();

    await CheckAsync(theme, "lobby", $"/games/{code}?playerId={seated}", page => page.Locator("[data-testid=ready]").WaitForAsync());
    await CheckAsync(theme, "lobby, a newcomer", $"/games/{code}", page => page.Locator("[data-testid=lobby]").WaitForAsync());
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task ClipTheTableButtonsToTheirCorners(string theme)
  {
    using var api = app.Api();
    var (code, ids) = await SeatAsync(api);
    var dealer = (await GameAsync(api, code)).Dealer!.Value;
    await CheckAsync(theme, "table, ready to deal", Table(code, ids[dealer]), page => page.Locator("[data-testid=deal]").WaitForAsync());

    await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids[dealer] });
    await BidAsync(api, code, ids, "Pass");
    await CheckAsync(theme, "table, your bid", Table(code, ids[(await GameAsync(api, code)).CurrentSeat!.Value]),
      page => page.Locator("[data-testid=bid-pad]").WaitForAsync());
    await CheckAsync(theme, "table, info sheet", Table(code, ids[0]), async page =>
    {
      await page.ClickAsync("[data-testid=game-info]");
      await page.Locator("[data-testid=game-info-sheet]").WaitForAsync();
    });
    await CheckAsync(theme, "table, leave confirm", Table(code, ids[0]), async page =>
    {
      await page.ClickAsync("[data-testid=leave-game]");
      await page.Locator("[data-testid=leave-confirm-box]").WaitForAsync();
    });

    foreach (var bid in new[] { "Four", "Pass", "Pass" })
      await BidAsync(api, code, ids, bid);
    var picker = (await GameAsync(api, code)).CurrentSeat!.Value;
    await CheckAsync(theme, "table, naming trump", Table(code, ids[picker]), async page =>
    {
      await page.ClickAsync("[data-testid=trump-suit-Hearts]");
      await Assertions.Expect(page.Locator("[data-testid=confirm-trump]")).ToBeEnabledAsync();
    });

    await PostAsync(api, $"/api/games/{code}/players/{ids[picker]}/trump", new { suit = "Hearts" });
    await PlayAnyCardAsync(api, code, ids[picker]);
    await CheckAsync(theme, "table, a card picked", Table(code, ids[(await GameAsync(api, code)).CurrentSeat!.Value]), async page =>
    {
      await page.Locator("[data-testid=hand] button[data-state=normal]").First.ClickAsync();
      await Assertions.Expect(page.Locator("[data-testid=play]")).ToBeEnabledAsync();
    });
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task ClipTheHossSwapButtonsToTheirCorners(string theme)
  {
    using var api = app.Api();
    var (code, ids) = await SeatAsync(api);
    await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids[(await GameAsync(api, code)).Dealer!.Value] });
    // Seat 1 deals: seats 2 and 3 pass, Alexandra (seat 0) goes Hoss, seat 1 passes; she names spades.
    foreach (var bid in new[] { "Pass", "Pass", "Hoss", "Pass" })
      await BidAsync(api, code, ids, bid);
    await PostAsync(api, $"/api/games/{code}/players/{ids[0]}/trump", new { suit = "Spades" });

    await CheckAsync(theme, "table, the Hoss swap", Table(code, ids[0]), async page =>
    {
      await page.ClickAsync("[data-testid=ask-other]");
      await page.Locator("[data-testid=hand] button[data-testid^=card-]").Last.ClickAsync();
      await Assertions.Expect(page.Locator("[data-testid=swap]")).ToBeEnabledAsync();
    });
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task ClipTheHandSummaryAndWonScreenButtonsToTheirCorners(string theme)
  {
    using var api = app.Api();
    var (code, ids) = await SeatAsync(api);
    await PlayHandAsync(api, code, ids);
    var dealer = (await GameAsync(api, code)).Dealer!.Value;
    await CheckAsync(theme, "hand summary, the dealer", Table(code, ids[dealer]), page => page.Locator("[data-testid=next-hand]").WaitForAsync());
    await CheckAsync(theme, "hand summary, another player", Table(code, ids[(dealer + 1) % 4]), page => page.Locator("[data-testid=next-hand]").WaitForAsync());

    for (var hand = 2; (await GameAsync(api, code)).Stage != GameStage.Finished; hand++)
    {
      hand.Should().BeLessThan(60, "North-South bids one every hand, so they reach 31 long before this");
      await PlayHandAsync(api, code, ids);
    }

    await CheckAsync(theme, "game won", Table(code, ids[0]), page => page.Locator("[data-testid=play-again]").WaitForAsync());
  }

  /// <summary>
  /// The page's buttons, tiles, pills and boxed fields (outermost only, on screen and not under a sheet), each marked with
  /// <c>data-corner-id</c> and returned with its box and corner radii in CSS pixels. A boxed MudBlazor field draws its
  /// border on a fieldset inside it: its corners are that fieldset's. What hangs out of a button on purpose (a tag
  /// above a card) is marked <c>data-corner-skip</c> and left out.
  /// </summary>
  private const string Mark = """
    () => {
      const sel = 'button, a.mud-button-root, [role=button], .mud-chip, .mud-input.mud-input-outlined';
      const out = [];
      for (const el of document.querySelectorAll('[data-corner-id]')) delete el.dataset.cornerId;
      for (const el of document.querySelectorAll('[data-corner-skip]')) delete el.dataset.cornerSkip;
      for (const el of document.querySelectorAll(sel)) {
        if (el.parentElement?.closest(sel)) continue;
        const r = el.getBoundingClientRect();
        let cs = getComputedStyle(el);
        if (r.width < 8 || r.height < 8 || cs.visibility === 'hidden' || Number(cs.opacity) < .05) continue;
        if (r.right <= 0 || r.bottom <= 0 || r.left >= innerWidth || r.top >= innerHeight) continue;
        const hit = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2);
        if (!hit || !(el === hit || el.contains(hit))) continue;
        const edge = el.querySelector(':scope > .mud-input-outlined-border');
        if (edge && parseFloat(cs.borderTopLeftRadius) === 0) cs = getComputedStyle(edge);
        const k = r.width / (el.offsetWidth || r.width);   // zoom
        const px = v => { v = v.split(' ')[0]; return v.endsWith('%') ? parseFloat(v) / 100 * r.width : parseFloat(v) * k; };
        let [tl, tr, br, bl] = [cs.borderTopLeftRadius, cs.borderTopRightRadius, cs.borderBottomRightRadius, cs.borderBottomLeftRadius].map(px);
        const f = Math.min(1, r.width / (tl + tr || 1), r.width / (bl + br || 1), r.height / (tl + bl || 1), r.height / (tr + br || 1));
        el.dataset.cornerId = String(out.length);
        // A piece that hangs out of the button on purpose (a card's GIVE UP tag, a note above it) is no part of its
        // face: it is left out of every photograph.
        for (const part of el.querySelectorAll('*')) {
          const p = part.getBoundingClientRect();
          if (p.width > 0 && (p.left < r.left - 1 || p.top < r.top - 1 || p.right > r.right + 1 || p.bottom > r.bottom + 1)) part.dataset.cornerSkip = '';
        }
        out.push({
          name: el.dataset.testid ?? el.getAttribute('aria-label') ?? (el.querySelector('input')?.getAttribute('placeholder') ? `field "${el.querySelector('input').getAttribute('placeholder')}"` : (el.innerText || '').trim().split('\n')[0].slice(0, 30)),
          x: r.left, y: r.top, w: r.width, h: r.height, tl: tl * f, tr: tr * f, br: br * f, bl: bl * f,
        });
      }
      return out;
    }
    """;

  /// <summary>Shows the marked buttons as they are ("show"), makes them invisible ("hide"), or takes the probe away ("off").</summary>
  private const string Paint = """
    mode => {
      let s = document.getElementById('corner-probe');
      if (!s) { s = document.createElement('style'); s.id = 'corner-probe'; document.head.appendChild(s); }
      s.textContent = mode === 'off' ? '' :
        '[data-corner-id] { box-shadow: none !important; outline: none !important; transition: none !important; }' +
        '[data-corner-skip] { visibility: hidden !important; }' +
        (mode === 'hide' ? '[data-corner-id] { opacity: 0 !important; }' : '');
    }
    """;

  /// <summary>
  /// For each marked button: the pixels inside its box, more than a pixel outside its rounded corner, that differ between
  /// the button shown and hidden (and are the same in both shown photographs): the button's index and "name: n pixels, up to d px out".
  /// </summary>
  private const string Leaks = """
    async ([shown, hidden, again, scale, boxes]) => {
      const load = async b64 => {
        const img = new Image();
        img.src = 'data:image/png;base64,' + b64;
        await img.decode();
        const c = document.createElement('canvas');
        c.width = img.width; c.height = img.height;
        const g = c.getContext('2d');
        g.drawImage(img, 0, 0);
        return g.getImageData(0, 0, c.width, c.height);
      };
      const [A, B, C] = await Promise.all([shown, hidden, again].map(load));
      const at = (P, Q, o) => Math.abs(P.data[o] - Q.data[o]) + Math.abs(P.data[o + 1] - Q.data[o + 1]) + Math.abs(P.data[o + 2] - Q.data[o + 2]);
      const out = [];
      for (const [index, b] of boxes.entries()) {
        let n = 0, worst = 0;
        for (const [r, cx, cy, sx, sy] of [[b.tl, b.x, b.y, 1, 1], [b.tr, b.x + b.w, b.y, -1, 1], [b.br, b.x + b.w, b.y + b.h, -1, -1], [b.bl, b.x, b.y + b.h, 1, -1]]) {
          if (r < 2) continue;
          const size = Math.ceil(r * scale);
          for (let j = 0; j < size; j++) for (let i = 0; i < size; i++) {
            const ux = (i + .5) / scale, uy = (j + .5) / scale;   // CSS px in from the corner
            const out = Math.hypot(r - ux, r - uy) - r;
            if (out <= 1) continue;   // on the curve: antialiasing
            const X = Math.floor((cx + sx * ux) * scale), Y = Math.floor((cy + sy * uy) * scale);
            if (X < 0 || Y < 0 || X >= A.width || Y >= A.height) continue;
            const o = (Y * A.width + X) * 4;
            if (at(A, C, o) > 12 || at(A, B, o) <= 40) continue;
            n++; worst = Math.max(worst, out);
          }
        }
        if (n > 0) out.push({ index, text: `${b.name}: ${n} pixels, up to ${worst.toFixed(1)}px outside its corner` });
      }
      return out;
    }
    """;

  /// <summary>Opens <paramref name="path"/> at each size, prepares it, and fails on any button painting past its corners.</summary>
  private async Task CheckAsync(string theme, string screen, string path, Func<IPage, Task> ready,
    IReadOnlyDictionary<string, string>? storage = null)
  {
    foreach (var (size, width, height, scale) in Sizes)
    {
      await using var context = await app.Browser.NewContextAsync(new()
      {
        BaseURL = app.BaseUrl,
        ViewportSize = new() { Width = width, Height = height },
        DeviceScaleFactor = scale,
        ReducedMotion = ReducedMotion.Reduce,
      });
      await SeatBook.RememberIn(context, path);
      await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
      foreach (var (key, value) in storage ?? new Dictionary<string, string>())
        await context.AddInitScriptAsync($"localStorage.setItem({JsonSerializer.Serialize(key)}, {JsonSerializer.Serialize(value)});");
      var page = await context.NewPageAsync();
      await page.GotoAsync(path);
      await ready(page);
      await page.EvaluateAsync("document.fonts.ready");
      await page.WaitForFunctionAsync(Settled);

      var at = $"{screen} ({theme}, {size} {width}x{height})";
      var boxes = await page.EvaluateAsync<JsonElement>(Mark);
      boxes.GetArrayLength().Should().BePositive($"{at} has buttons to check");
      await page.EvaluateAsync(Paint, "show");
      var shown = await ShotAsync(page);
      await page.EvaluateAsync(Paint, "hide");
      var hidden = await ShotAsync(page);
      await page.EvaluateAsync(Paint, "show");
      var again = await ShotAsync(page);
      await page.EvaluateAsync(Paint, "off");

      var leaks = await page.EvaluateAsync<JsonElement>(Leaks, new object[] { shown, hidden, again, scale, boxes });
      var found = new List<string>();
      foreach (var leak in leaks.EnumerateArray())
      {
        var box = boxes[leak.GetProperty("index").GetInt32()];
        found.Add(leak.GetProperty("text").GetString()!);
        // A close-up of each offender, for the report (test-results/screenshots/corners-*.png).
        Directory.CreateDirectory(Screens.Directory);
        await page.ScreenshotAsync(new()
        {
          Path = Path.Combine(Screens.Directory, $"corners-{theme}-{size}-{Slug(screen)}-{Slug(box.GetProperty("name").GetString()!)}.png"),
          Animations = ScreenshotAnimations.Disabled,
          Clip = new() { X = (float)box.GetProperty("x").GetDouble() - 8, Y = (float)box.GetProperty("y").GetDouble() - 8,
                         Width = (float)box.GetProperty("w").GetDouble() + 16, Height = (float)box.GetProperty("h").GetDouble() + 16 },
        });
      }

      found.Should().BeEmpty($"nothing a button paints reaches past its rounded corners on {at}");
    }
  }

  private static async Task<string> ShotAsync(IPage page) =>
    Convert.ToBase64String(await page.ScreenshotAsync(new() { Animations = ScreenshotAnimations.Disabled }));

  private static string Slug(string text) => string.Concat(text.Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-')).Trim('-');

  private static Task Landing(IPage page) => page.Locator("[data-testid=play-friends]").WaitForAsync();

  /// <summary>True once no finite animation (a sheet dropping in, a card landing) is still running.</summary>
  private const string Settled =
    "() => document.getAnimations().every(a => a.playState !== 'running' || a.effect?.getComputedTiming().iterations === Infinity)";

  private static string Table(int code, int playerId) => $"/games/{code}/play?playerId={playerId}";

  /// <summary>A new game with Alexandra, Bob, Christopher and Dee seated (seats 0-3) and ready.</summary>
  private static async Task<(int Code, Dictionary<int, int> Ids)> SeatAsync(HttpClient api)
  {
    var code = (await PostAsync(api, "/api/games", null)).GetProperty("gameId").GetInt32();
    var ids = new Dictionary<int, int>();   // seat → player id
    foreach (var (name, team) in new[] { ("Alexandra", "NorthSouth"), ("Bob", "EastWest"), ("Christopher", "NorthSouth"), ("Dee", "EastWest") })
    {
      var joined = await PostAsync(api, $"/api/games/{code}/players", new { name, team });
      ids[joined.GetProperty("seat").GetInt32()] = joined.GetProperty("playerId").GetInt32();
    }
    foreach (var id in ids.Values)
      await PostAsync(api, $"/api/games/{code}/players/{id}/ready", null);
    return (code, ids);
  }

  private static async Task BidAsync(HttpClient api, int code, IReadOnlyDictionary<int, int> ids, string bid)
  {
    var game = await GameAsync(api, code);
    await PostAsync(api, $"/api/games/{code}/players/{ids[game.CurrentSeat!.Value]}/bids", new { bid });
  }

  /// <summary>Deals (if needed), bids (North-South one, the others pass), names spades and plays six tricks through the API.</summary>
  private static async Task PlayHandAsync(HttpClient api, int code, IReadOnlyDictionary<int, int> ids)
  {
    for (var step = 0; step < 100; step++)
    {
      var game = await GameAsync(api, code);
      var seat = game.CurrentSeat ?? -1;
      switch (game.Stage)
      {
        case GameStage.ReadyToDeal when step == 0:
          await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids[game.Dealer!.Value] });
          break;
        case GameStage.Bidding:
          var ours = new Seat(seat).Team == Team.NorthSouth && game.Bids.All(b => new Seat(b.Seat).Team != Team.NorthSouth || b.Bid == Bid.Pass);
          await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/bids", new { bid = ours ? "One" : "Pass" });
          break;
        case GameStage.SelectingTrump:
          await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/trump", new { suit = "Spades" });
          break;
        case GameStage.Playing:
          await PlayAnyCardAsync(api, code, ids[seat]);
          break;
        default:
          return;
      }
    }

    throw new InvalidOperationException("The hand did not finish.");
  }

  /// <summary>Plays the first card of the player's hand that the server accepts (a 400 changes nothing).</summary>
  private static async Task PlayAnyCardAsync(HttpClient api, int code, int playerId)
  {
    var mine = await (await api.GetAsync($"/api/games/{code}?playerId={playerId}")).Content.ReadFromJsonAsync<GameResponse>();
    foreach (var card in mine!.Hand)
    {
      using var response = await api.PostAsJsonAsync($"/api/games/{code}/players/{playerId}/cards", new { card });
      if (response.IsSuccessStatusCode)
        return;
    }

    throw new InvalidOperationException($"No card of player {playerId} could be played.");
  }

  private static async Task<GameResponse> GameAsync(HttpClient api, int code) =>
    (await (await api.GetAsync($"/api/games/{code}")).Content.ReadFromJsonAsync<GameResponse>())!;

  private static async Task<JsonElement> PostAsync(HttpClient api, string path, object? body)
  {
    using var response = body is null ? await api.PostAsync(path, null) : await api.PostAsJsonAsync(path, body);
    response.EnsureSuccessStatusCode();
    return response.Content.Headers.ContentLength == 0 ? default : await response.Content.ReadFromJsonAsync<JsonElement>();
  }
}
