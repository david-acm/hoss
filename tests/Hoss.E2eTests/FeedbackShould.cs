using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.E2eTests;

/// <summary>
/// The feedback button every screen carries. HotDice's first placement sat on top of Pass Turn (farkle #401); here
/// the button's box is checked against every control and the hand on every screen — landing, lobby, each game stage,
/// the open info sheet, the hand summary and the won screen — at the three viewports in both themes, and it must add
/// no scroll. The game is driven through the API (as in <see cref="SummaryShould"/>) and each screen is opened by the
/// player who acts.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class FeedbackShould(HossAppFixture app)
{
  private const int MaxHands = 60;

  private static readonly string[] Themes = ["wood", "neon"];

  /// <summary>The whole top-right corner bar (sound, settings, feedback): <see cref="Guard"/> checks it as one box.</summary>
  internal const string Corner = "[data-testid=corner-bar]";

  // Every control and the main things a player reads, never covered by the button (the feedback button unless another
  // selector is given, e.g. the table's Leave game button or the whole corner bar). Its own box and what it holds are
  // left out.
  internal const string Guard = """
    selector => {
      const button = document.querySelector(selector || '[data-testid=feedback-button]');
      if (!button) return { missing: true };
      const r = button.getBoundingClientRect();
      const hits = b => r.left < b.right && b.left < r.right && r.top < b.bottom && b.top < r.bottom;
      const watched = 'button, a[href], input, textarea, select, [role=button], [data-testid=hand], [data-testid=bid-pad], '
        + '[data-testid=first-to], [data-testid=total-us], [data-testid=total-them], [data-testid=trick-race], [data-testid=status], [data-testid^=seat-badge-], [data-testid=bid-cards] [data-place], [data-testid=won-bid], '
        + '[data-testid=game-code], [data-testid=resume-strip]';
      const covered = [...document.querySelectorAll(watched)]
        .filter(e => !button.contains(e) && !e.contains(button))
        .filter(e => { const b = e.getBoundingClientRect(); return b.width > 0 && b.height > 0 && getComputedStyle(e).visibility !== 'hidden'; })
        .filter(e => hits(e.getBoundingClientRect()))
        .map(e => e.dataset.testid || (e.getAttribute('aria-label') ?? e.textContent).trim().slice(0, 30) || e.tagName);
      const top = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2);
      const root = document.documentElement;
      return {
        missing: false,
        covered,
        onTop: button.contains(top),
        inView: r.left >= 0 && r.top >= 0 && r.right <= innerWidth && r.bottom <= innerHeight && r.width >= 40 && r.height >= 40,
        scrolls: root.scrollHeight > innerHeight || root.scrollWidth > innerWidth,
      };
    }
    """;

  [Fact]
  public async Task CoverNothingOnAnyScreenAtAnyViewportInEitherTheme()
  {
    using var api = app.Api();

    await AssertClearAsync("landing", "/", p => p.Locator("[data-testid=play-friends]").WaitForAsync());

    var code = await CreateGameAsync(api);
    var ids = new Dictionary<int, int>();   // seat → player id
    foreach (var (name, team) in new[] { ("Alice", "NorthSouth"), ("Bob", "EastWest"), ("Carol", "NorthSouth"), ("Dave", "EastWest") })
    {
      var joined = await PostAsync(api, $"/api/games/{code}/players", new { name, team });
      ids[joined.GetProperty("seat").GetInt32()] = joined.GetProperty("playerId").GetInt32();
    }

    await AssertClearAsync("lobby", $"/games/{code}?playerId={ids[0]}", p => p.Locator("[data-testid=ready]").WaitForAsync());
    await AssertClearAsync("landing-resume", "/", p => p.Locator("[data-testid=resume-strip]").WaitForAsync(),
      new Dictionary<string, string> { ["hoss-seat"] = SeatBook.Stored(code, ids[0]) });

    foreach (var id in ids.Values)
      await PostAsync(api, $"/api/games/{code}/players/{id}/ready", null);
    var game = await GameAsync(api, code);
    await AssertClearAsync("ready-to-deal", Table(code, ids[game.Dealer!.Value]), p => p.Locator("[data-testid=deal]").WaitForAsync(), leave: true);

    await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids[game.Dealer!.Value] });
    game = await GameAsync(api, code);
    await AssertClearAsync("bidding", Table(code, ids[game.CurrentSeat!.Value]), p => p.Locator("[data-testid=bid-pad]").WaitForAsync(), leave: true);

    var bidder = game.CurrentSeat!.Value;
    await PostAsync(api, $"/api/games/{code}/players/{ids[bidder]}/bids", new { bid = "One" });
    for (game = await GameAsync(api, code); game.Stage == GameStage.Bidding; game = await GameAsync(api, code))
      await PostAsync(api, $"/api/games/{code}/players/{ids[game.CurrentSeat!.Value]}/bids", new { bid = "Pass" });
    await AssertClearAsync("trump", Table(code, ids[bidder]), p => p.Locator("[data-testid=confirm-trump]").WaitForAsync(), leave: true);

    await PostAsync(api, $"/api/games/{code}/players/{ids[bidder]}/trump", new { suit = "Spades" });
    game = await GameAsync(api, code);
    await AssertClearAsync("playing", Table(code, ids[game.CurrentSeat!.Value]), p => p.Locator("[data-testid=play]").WaitForAsync(), leave: true);
    await AssertClearAsync("game-info-sheet", Table(code, ids[game.CurrentSeat!.Value]), async p =>
    {
      await p.ClickAsync("[data-testid=game-info]");
      await p.Locator("[data-testid=game-info-sheet]").WaitForAsync();
    });

    await PlayHandAsync(api, code, ids);
    await AssertClearAsync("hand-summary", Table(code, ids[0]), p => p.Locator("[data-testid=next-hand]").WaitForAsync());

    for (var hand = 2; (await GameAsync(api, code)).Stage != GameStage.Finished; hand++)
    {
      hand.Should().BeLessThan(MaxHands, "North-South bids one every hand, so they reach 31 long before this");
      await PlayHandAsync(api, code, ids, deal: true);
    }

    await AssertClearAsync("game-won", Table(code, ids[0]), p => p.Locator("[data-testid=play-again]").WaitForAsync());

    var (hoss, ana) = await HossDeclaredAsync(api);
    await AssertClearAsync("hoss-swap", Table(hoss, ana), p => p.Locator("[data-testid=swap]").WaitForAsync(), leave: true);
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task ShowTheButtonAndItsDialogAtTheTable(string theme)
  {
    using var api = app.Api();
    var (code, player) = await HossDeclaredAsync(api);

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"10-feedback-button-{theme}", Table(code, player), async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=feedback-button]")).ToBeVisibleAsync();
      await page.Locator("[data-testid=swap]").WaitForAsync();
    }, theme);

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"10-feedback-dialog-{theme}", Table(code, player), async page =>
    {
      await page.Locator("[data-testid=swap]").WaitForAsync();
      await page.ClickAsync("[data-testid=feedback-button]");
      await page.ClickAsync("[data-testid=feedback-category-Idea]");
      await page.Locator("#feedback-message").FillAsync("Let me sort my hand by suit.");
      await Assertions.Expect(page.Locator("[data-testid=feedback-send]")).ToBeEnabledAsync();
    }, theme);
  }

  [Fact]
  public async Task SendFeedbackAndSayThanks()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator("[data-testid=play-friends]").WaitForAsync();

    await page.ClickAsync("[data-testid=feedback-button]");
    await page.ClickAsync("[data-testid=feedback-category-Bug]");
    await page.Locator("#feedback-message").FillAsync("e2e: the landing page looks fine");
    await page.ClickAsync("[data-testid=feedback-send]");

    await Assertions.Expect(page.Locator("[data-testid=feedback-thanks]")).ToContainTextAsync("Thanks!");
  }

  /// <summary>
  /// Once sent, the text field is gone (it held the focus): the thanks keeps it, so Escape still closes the dialog, and
  /// the focus is back on the feedback button.
  /// </summary>
  [Fact]
  public async Task CloseTheThanksWithEscapeAndGiveTheFocusBackToTheButton()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator("[data-testid=play-friends]").WaitForAsync();
    await page.ClickAsync("[data-testid=feedback-button]");
    await page.Locator("#feedback-message").FillAsync("e2e: Escape closes the thanks");
    await page.ClickAsync("[data-testid=feedback-send]");
    await Assertions.Expect(page.Locator("[data-testid=feedback-thanks]")).ToBeVisibleAsync();

    await page.Keyboard.PressAsync("Escape");

    await Assertions.Expect(page.Locator("[data-testid=feedback-dialog]")).ToBeHiddenAsync();
    await Assertions.Expect(page.Locator("[data-testid=feedback-button]")).ToBeFocusedAsync();
  }

  /// <summary>
  /// Opens <paramref name="path"/> in each theme at each viewport and checks the button covers nothing; on a table in play
  /// (<paramref name="leave"/>) the Leave game button beside the ⓘ is checked the same way.
  /// </summary>
  private async Task AssertClearAsync(string screen, string path, Func<IPage, Task> ready, IReadOnlyDictionary<string, string>? storage = null,
    bool leave = false)
  {
    foreach (var theme in Themes)
      foreach (var (name, width, height) in Screens.Viewports)
      {
        await using var context = await app.Browser.NewContextAsync(new()
        {
          BaseURL = app.BaseUrl,
          ViewportSize = new() { Width = width, Height = height },
          ReducedMotion = ReducedMotion.Reduce,   // nothing moving under the button while it is measured
        });
        await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
        await SeatBook.RememberIn(context, path);   // the seat's token, as the browser that took the seat holds it
        foreach (var (key, value) in storage ?? new Dictionary<string, string>())
          await context.AddInitScriptAsync($"localStorage.setItem({JsonSerializer.Serialize(key)}, {JsonSerializer.Serialize(value)});");
        var page = await context.NewPageAsync();
        await page.GotoAsync(path);
        await ready(page);
        await Assertions.Expect(page.Locator("[data-testid=feedback-button]")).ToBeVisibleAsync();

        var at = $"{screen} at {name} {width}x{height} ({theme})";
        var check = await page.EvaluateAsync<JsonElement>(Guard);
        check.GetProperty("missing").GetBoolean().Should().BeFalse($"{at} must show the feedback button");
        check.GetProperty("covered").EnumerateArray().Select(e => e.GetString()).Should().BeEmpty($"the feedback button must cover nothing on {at}");
        check.GetProperty("onTop").GetBoolean().Should().BeTrue($"nothing may cover the feedback button on {at}");
        check.GetProperty("inView").GetBoolean().Should().BeTrue($"the feedback button must sit inside the viewport, at least 40px, on {at}");
        check.GetProperty("scrolls").GetBoolean().Should().BeFalse($"{at} must not scroll");

        // The bar the button sits in (sound, settings, feedback): the same promise for the whole of it.
        var corner = await page.EvaluateAsync<JsonElement>(Guard, Corner);
        corner.GetProperty("missing").GetBoolean().Should().BeFalse($"{at} must show the corner bar");
        corner.GetProperty("covered").EnumerateArray().Select(e => e.GetString()).Should().BeEmpty($"the corner bar must cover nothing on {at}");
        corner.GetProperty("onTop").GetBoolean().Should().BeTrue($"nothing may cover the corner bar on {at}");
        corner.GetProperty("inView").GetBoolean().Should().BeTrue($"the corner bar must sit inside the viewport on {at}");

        if (!leave)
          continue;
        var exit = await page.EvaluateAsync<JsonElement>(Guard, "[data-testid=leave-game]");
        exit.GetProperty("missing").GetBoolean().Should().BeFalse($"{at} must show the Leave game button");
        exit.GetProperty("covered").EnumerateArray().Select(e => e.GetString()).Should().BeEmpty($"the Leave game button must cover nothing on {at}");
        exit.GetProperty("onTop").GetBoolean().Should().BeTrue($"nothing may cover the Leave game button on {at}");
        exit.GetProperty("inView").GetBoolean().Should().BeTrue($"the Leave game button must sit inside the viewport, at least 40px, on {at}");
      }
  }

  private static string Table(int code, int playerId) => $"/games/{code}/play?playerId={playerId}";

  /// <summary>Four players sit down and ready up; Ben (seat 1) deals; Cy and Dee pass, Ana calls Hoss, Ben passes; Ana names spades.</summary>
  private static async Task<(int Code, int Ana)> HossDeclaredAsync(HttpClient api)
  {
    var code = await CreateGameAsync(api);
    var ids = new Dictionary<string, int>();
    foreach (var (name, team) in new[] { ("Ana", "NorthSouth"), ("Ben", "EastWest"), ("Cy", "NorthSouth"), ("Dee", "EastWest") })
      ids[name] = (await PostAsync(api, $"/api/games/{code}/players", new { name, team })).GetProperty("playerId").GetInt32();
    foreach (var id in ids.Values)
      await PostAsync(api, $"/api/games/{code}/players/{id}/ready", null);

    await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids["Ben"] });
    foreach (var (name, bid) in new[] { ("Cy", "Pass"), ("Dee", "Pass"), ("Ana", "Hoss"), ("Ben", "Pass"), ("Cy", "Pass"), ("Dee", "Pass") })
      await PostAsync(api, $"/api/games/{code}/players/{ids[name]}/bids", new { bid });
    await PostAsync(api, $"/api/games/{code}/players/{ids["Ana"]}/trump", new { suit = "Spades" });
    return (code, ids["Ana"]);
  }

  /// <summary>Deals (when asked), bids (North-South one, the others pass), names spades and plays six tricks through the API.</summary>
  private static async Task PlayHandAsync(HttpClient api, int code, IReadOnlyDictionary<int, int> ids, bool deal = false)
  {
    for (var step = 0; step < 100; step++)
    {
      var game = await GameAsync(api, code);
      var seat = game.CurrentSeat ?? -1;
      switch (game.Stage)
      {
        case GameStage.ReadyToDeal when deal && step == 0:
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
    var mine = await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}?playerId={playerId}"));
    foreach (var card in mine.Hand)
    {
      using var response = await api.PostAsJsonAsync($"/api/games/{code}/players/{playerId}/cards", new { card });
      if (response.IsSuccessStatusCode)
        return;
      response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    throw new InvalidOperationException($"No card of player {playerId} could be played.");
  }

  private static async Task<int> CreateGameAsync(HttpClient api)
  {
    for (var attempt = 0; attempt < 3; attempt++)
    {
      using var response = await api.PostAsync("/api/games", null);
      if (response.StatusCode != HttpStatusCode.Conflict)
        return (await ReadAsync<JsonElement>(response)).GetProperty("gameId").GetInt32();
    }

    throw new InvalidOperationException("Couldn't create a game.");
  }

  private static async Task<GameResponse> GameAsync(HttpClient api, int code) =>
    await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}"));

  private static async Task<JsonElement> PostAsync(HttpClient api, string path, object? body)
  {
    using var response = body is null ? await api.PostAsync(path, null) : await api.PostAsJsonAsync(path, body);
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadFromJsonAsync<JsonElement>();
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
