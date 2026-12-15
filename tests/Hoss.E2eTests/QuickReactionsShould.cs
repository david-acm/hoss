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

      await Assertions.Expect(page.Locator("[data-testid=reaction-fan] button")).ToHaveCountAsync(8);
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

  private static async Task AssertInViewAsync(IPage page, string selector)
  {
    var box = (await page.Locator(selector).BoundingBoxAsync())!;
    var size = page.ViewportSize!;
    (box.X >= 0 && box.Y >= 0 && box.X + box.Width <= size.Width && box.Y + box.Height <= size.Height)
      .Should().BeTrue($"{selector} ({box.X},{box.Y} {box.Width}x{box.Height}) must be in view at {size.Width}x{size.Height}");
  }

  private static async Task<IPage> OpenAsync(IBrowserContext context, string code, int playerId)
  {
    var page = await context.NewPageAsync();
    await OpenAsync(page, code, playerId);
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

  private static async Task<string> CreateGameAsync(HttpClient api) =>
    (await ReadAsync<CreateGameResponse>(await api.PostAsync("/api/games", null))).GameId.ToString();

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
