using System.Net.Http.Json;
using Hoss.Domain;
using Hoss.Features.CreateGame;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Features.JoinGame;

namespace Hoss.E2eTests;

/// <summary>
/// Quick reactions (and the bots' faces) in real browsers, with their feature flags on: Alice and Bob each at their own
/// screen; Alice taps her badge, picks "Nice!", and both screens show it by her seat (hers at the bottom, Bob's on his
/// right). Frames at the three viewports: the fan open, a reaction by a seat, and the bots' own faces.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class QuickReactionsShould(HossAppFixture app)
{
  [Fact]
  public async Task ShowAReactionOnEveryScreenAtTheTable()
  {
    using var flags = app.WithFlags(HossFeatures.QuickReactions);
    using var api = app.Api();
    var (code, ids) = await DealtGameAsync(api);
    await using var alices = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    await using var bobs = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var alice = await OpenAsync(alices, code, ids[0]);
    var bob = await OpenAsync(bobs, code, ids[1]);

    await alice.Locator("[data-testid=my-badge]").ClickAsync();
    await alice.Locator("[data-testid=quick-nice]").ClickAsync();

    var mine = alice.Locator("[data-testid=reaction][data-kind=Quick]");
    await Assertions.Expect(mine).ToHaveAttributeAsync("data-spot", "bottom");
    await Assertions.Expect(mine).ToContainTextAsync("Nice!");
    var hers = bob.Locator("[data-testid=reaction][data-kind=Quick]");
    await Assertions.Expect(hers).ToHaveAttributeAsync("data-spot", "right");
    await Assertions.Expect(hers).ToContainTextAsync("Alice: Nice!");
    await Assertions.Expect(alice.Locator("[data-testid=reaction-fan]")).ToHaveCountAsync(0);
  }

  [Fact]
  public async Task KeepThePlainBadgeWithTheFlagOff()
  {
    using var api = app.Api();
    var (code, ids) = await DealtGameAsync(api);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context, code, ids[0]);

    await page.Locator("[data-testid=my-badge]").ClickAsync();

    await Assertions.Expect(page.Locator("[data-testid=my-badge]")).ToHaveJSPropertyAsync("tagName", "SPAN");
    await Assertions.Expect(page.Locator("[data-testid=reaction-fan]")).ToHaveCountAsync(0);
  }

  [Fact]
  public async Task OpenTheFanAndShowTheReactionAtEverySize()
  {
    using var flags = app.WithFlags(HossFeatures.QuickReactions);
    using var api = app.Api();

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "40-quick-reactions-fan", "/", async page =>
    {
      var (code, ids) = await DealtGameAsync(api);
      await OpenAsync(page, code, ids[0]);

      await page.Locator("[data-testid=my-badge]").ClickAsync();

      await Assertions.Expect(page.Locator("[data-testid=reaction-fan] button")).ToHaveCountAsync(global::Hoss.Features.QuickReactions.QuickReactions.All.Count);
      await AssertInViewAsync(page, "[data-testid=reaction-fan]");
    });

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "41-quick-reactions-said", "/", async page =>
    {
      var (code, ids) = await DealtGameAsync(api);
      await OpenAsync(page, code, ids[0]);

      await page.Locator("[data-testid=my-badge]").ClickAsync();
      await page.Locator("[data-testid=quick-sorry-partner]").ClickAsync();

      await Assertions.Expect(page.Locator("[data-testid=reaction][data-kind=Quick]")).ToBeVisibleAsync();
    });
  }

  [Fact]
  public async Task GiveEachBotItsOwnFace()
  {
    using var flags = app.WithFlags(HossFeatures.BotVoices, HossFeatures.QuickReactions);
    using var api = app.Api();

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "42-bot-voices", "/", async page =>
    {
      var code = await CreateGameAsync(api);
      var alice = await ReadAsync<JoinGameResponse>(await api.PostAsJsonAsync($"/api/games/{code}/players", new { name = "Alice", team = "NorthSouth" }));
      foreach (var team in new[] { "NorthSouth", "EastWest", "EastWest" })
        await PostAsync(api, $"/api/games/{code}/players/{alice.PlayerId}/bots", new { team, level = "Easy" });
      (await api.PostAsync($"/api/games/{code}/players/{alice.PlayerId}/ready", null)).EnsureSuccessStatusCode();

      await OpenAsync(page, code, alice.PlayerId, stage: null);

      var faces = page.Locator(".seats [data-testid=bot-marker]");
      await Assertions.Expect(faces).ToHaveCountAsync(3);
      (await faces.EvaluateAllAsync<string[]>("ms => ms.map(m => m.dataset.face)")).Should().OnlyHaveUniqueItems()
        .And.OnlyContain(f => f == "steady" || f == "bright" || f == "wry" || f == "warm");
    });
  }

  public static TheoryData<int, int> Sizes() => new() { { 390, 844 }, { 375, 553 }, { 1280, 800 }, { 1920, 1080 } };

  /// <summary>
  /// The badge that opens the fan takes a tap of at least 44x44 px (its hit area reaches past the drawn chip) in a row
  /// no taller than before, and neither the chip nor its tap area lies over the corner bar, the status banner, the
  /// hand or the main button; the table still never scrolls.
  /// </summary>
  [Theory]
  [MemberData(nameof(Sizes))]
  public async Task GiveTheBadgeAFullSizedTapThatCoversNoControl(int width, int height)
  {
    using var flags = app.WithFlags(HossFeatures.QuickReactions);
    using var api = app.Api();
    var (code, ids) = await DealtGameAsync(api);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = width, Height = height }, HasTouch = width < 1000 });
    await context.AddInitScriptAsync($"localStorage.setItem('{HintKey}', 'shown');");
    var page = await OpenAsync(context, code, ids[0]);

    var report = await page.EvaluateAsync<string[]>("""
      () => {
        const out = [];
        const badge = document.querySelector('[data-testid=my-badge]');
        const b = badge.getBoundingClientRect();
        const x = b.left + b.width / 2;
        const top = b.top + b.height / 2 - 21, bottom = b.top + b.height / 2 + 21;
        for (const y of [top, bottom])
          { const e = document.elementFromPoint(x, y); if (!e?.closest("[data-testid=my-badge]")) out.push(`no badge under (${Math.round(x)},${Math.round(y)}): ${e?.tagName}.${e?.className} badge ${Math.round(b.top)}-${Math.round(b.bottom)}`); }
        if (b.width < 44) out.push(`badge only ${Math.round(b.width)}px wide`);
        const reach = { left: b.left, right: b.right, top: Math.min(b.top, top), bottom: Math.max(b.bottom, bottom) };
        const controls = document.querySelectorAll('[data-testid=corner-bar], [data-testid=status], [data-testid=hand] .playing-card, .actions button');
        for (const c of controls) {
          const r = c.getBoundingClientRect();
          if (r.width === 0) continue;
          const w = Math.min(r.right, reach.right) - Math.max(r.left, reach.left), h = Math.min(r.bottom, reach.bottom) - Math.max(r.top, reach.top);
          if (w > 0 && h > 0) out.push(`badge's tap reaches over ${c.dataset.testid ?? c.className} (${Math.round(w)}x${Math.round(h)})`);
        }
        const row = document.querySelector('.status-line').getBoundingClientRect();
        if (row.height > 36 * (parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--hoss-zoom')) || 1) + 1) out.push(`status row ${row.height}px tall`);
        if (document.documentElement.scrollHeight > innerHeight || document.documentElement.scrollWidth > innerWidth) out.push('the table scrolls');
        return out;
      }
      """);

    report.Should().BeEmpty($"at {width}x{height}");
  }

  /// <summary>
  /// The one-time peek: after the first trick, while the table waits on another seat, the fan opens a little by itself
  /// with three reactions, in view and over no control, then tucks back; the device remembers it, so a reload never
  /// peeks again.
  /// </summary>
  [Fact]
  public async Task PeekTheFanOnceOnThisDevice()
  {
    using var flags = app.WithFlags(HossFeatures.QuickReactions);
    using var api = app.Api();
    var (code, alice) = await AfterTheFirstTrickAsync(api);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true });
    var page = await OpenAsync(context, code, alice, stage: "Playing");

    var peek = page.Locator("[data-testid=reaction-peek]");
    await Assertions.Expect(peek).ToBeVisibleAsync(new() { Timeout = 15_000 });
    await Assertions.Expect(peek.Locator(".quick")).ToHaveCountAsync(3);
    await AssertInViewAsync(page, "[data-testid=reaction-peek]");
    (await page.EvaluateAsync<string[]>("""
      () => {
        const p = document.querySelector('[data-testid=reaction-peek]').getBoundingClientRect();
        const out = [];
        for (const c of document.querySelectorAll('[data-testid=corner-bar], [data-testid=status], [data-testid=my-badge], [data-testid=hand] .playing-card, .actions button')) {
          const r = c.getBoundingClientRect();
          if (Math.min(r.right, p.right) - Math.max(r.left, p.left) > 0 && Math.min(r.bottom, p.bottom) - Math.max(r.top, p.top) > 0)
            out.push(c.dataset.testid ?? c.className);
        }
        return out;
      }
      """)).Should().BeEmpty("the peek covers no control");

    await Assertions.Expect(peek).ToHaveCountAsync(0, new() { Timeout = 10_000 });
    (await page.EvaluateAsync<string?>($"() => localStorage.getItem('{HintKey}')")).Should().NotBeNull();

    await page.ReloadAsync();
    await Assertions.Expect(page.Locator("[data-testid=my-badge]")).ToHaveAttributeAsync("data-peek", "seen");
    await Assertions.Expect(peek).ToHaveCountAsync(0);
  }

  /// <summary>With reduced motion the peek is a still glow on the badge instead of the moving fan.</summary>
  [Fact]
  public async Task GlowTheBadgeInsteadOfPeekingWithReducedMotion()
  {
    using var flags = app.WithFlags(HossFeatures.QuickReactions);
    using var api = app.Api();
    var (code, alice) = await AfterTheFirstTrickAsync(api);
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true, ReducedMotion = ReducedMotion.Reduce,
    });
    var page = await OpenAsync(context, code, alice, stage: "Playing");

    var badge = page.Locator("[data-testid=my-badge]");
    await Assertions.Expect(badge).ToHaveAttributeAsync("data-peek", "now", new() { Timeout = 15_000 });
    await Assertions.Expect(page.Locator("[data-testid=reaction-peek]")).ToBeHiddenAsync();
    (await badge.EvaluateAsync<string>("b => getComputedStyle(b).outlineStyle")).Should().Be("solid");
  }

  private const string HintKey = "hoss-reaction-hint";

  /// <summary>Four people at a dealt table, played through the API until a trick is taken and the table waits on someone other than Alice.</summary>
  private static async Task<(string Code, int Alice)> AfterTheFirstTrickAsync(HttpClient api)
  {
    var (code, ids) = await DealtGameAsync(api);
    for (var step = 0; step < 60; step++)
    {
      var game = await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}"));
      var seat = game.CurrentSeat ?? -1;
      if (game.Stage == GameStage.Playing && game.LastTrick is not null && seat != 0)
        return (code, ids[0]);
      switch (game.Stage)
      {
        case GameStage.Bidding:
          await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/bids", new { bid = game.Bids.Count == 0 ? "Two" : "Pass" });
          break;
        case GameStage.SelectingTrump:
          await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/trump", new { suit = "Spades" });
          break;
        case GameStage.Playing:
          await SummaryShould.PlayAnyCardAsync(api, code, ids[seat]);
          break;
        default:
          throw new InvalidOperationException($"Unexpected stage {game.Stage}.");
      }
    }

    throw new InvalidOperationException("No trick was taken.");
  }

  private static async Task AssertInViewAsync(IPage page, string selector)
  {
    var box = (await page.Locator(selector).BoundingBoxAsync())!;
    var size = page.ViewportSize!;
    (box.X >= 0 && box.Y >= 0 && box.X + box.Width <= size.Width && box.Y + box.Height <= size.Height)
      .Should().BeTrue($"{selector} ({box.X},{box.Y} {box.Width}x{box.Height}) must be in view at {size.Width}x{size.Height}");
  }

  private static async Task<IPage> OpenAsync(IBrowserContext context, string code, int playerId, string? stage = "Bidding")
  {
    var page = await context.NewPageAsync();
    await OpenAsync(page, code, playerId, stage);
    return page;
  }

  private static async Task OpenAsync(IPage page, string code, int playerId, string? stage = "Bidding")
  {
    await SeatBook.RememberIn(page, $"/games/{code}/play?playerId={playerId}");
    await page.GotoAsync($"/games/{code}/play?playerId={playerId}");
    if (stage is not null)
      await Assertions.Expect(page.Locator("[data-testid=game]")).ToHaveAttributeAsync("data-stage", stage);
    else
      await Assertions.Expect(page.Locator("[data-testid=my-badge]")).ToBeVisibleAsync();
  }

  /// <summary>A new game, four people seated and ready, the first hand dealt; returns seat → player id.</summary>
  private static async Task<(string Code, IReadOnlyDictionary<int, int> Ids)> DealtGameAsync(HttpClient api)
  {
    var code = await CreateGameAsync(api);
    var ids = new Dictionary<int, int>();
    foreach (var (name, team) in new[] { ("Alice", "NorthSouth"), ("Bob", "EastWest"), ("Carol", "NorthSouth"), ("Dave", "EastWest") })
    {
      var joined = await ReadAsync<JoinGameResponse>(await api.PostAsJsonAsync($"/api/games/{code}/players", new { name, team }));
      ids[joined.Seat] = joined.PlayerId;
    }

    foreach (var id in ids.Values)
      (await api.PostAsync($"/api/games/{code}/players/{id}/ready", null)).EnsureSuccessStatusCode();

    var game = await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}"));
    await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids[game.Dealer!.Value] });
    return (code, ids);
  }

  private static async Task<string> CreateGameAsync(HttpClient api) => (await NewGame.CreateAsync(api)).ToString();

  private static async Task PostAsync(HttpClient api, string path, object body)
  {
    using var response = await api.PostAsJsonAsync(path, body);
    response.EnsureSuccessStatusCode();
  }

  private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
  {
    using (response)
    {
      response.EnsureSuccessStatusCode();
      return (await response.Content.ReadFromJsonAsync<T>())!;
    }
  }
}
