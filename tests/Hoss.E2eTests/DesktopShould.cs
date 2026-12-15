using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Hoss.E2eTests;

/// <summary>
/// The table at desktop widths in a real browser, in both themes: four players seated, dealt, bid and into
/// the second trick through the API, then the player whose turn it is opens the table. Each frame fails if
/// it scrolls. Also pins the theme on first paint: a neon player never sees the wooden table.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class DesktopShould(HossAppFixture app)
{
  [Theory]
  [InlineData("wood", "09-trick-play")]
  [InlineData("neon", "09-trick-play-neon")]
  public async Task SeatEveryoneAroundTheFeltWithTheGameInfoBeside(string theme, string step)
  {
    using var api = app.Api();
    var (code, viewer) = await IntoTheSecondTrickAsync(api);

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, step, $"/games/{code}/play?playerId={viewer}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("PICK A CARD TO PLAY");
      await Assertions.Expect(page.Locator("[data-testid=table-seat-top] [data-testid^=card-backs-] .back")).ToHaveCountAsync(5);
      if (page.ViewportSize!.Width >= 1024)
      {
        await Assertions.Expect(page.Locator("[data-testid=side-panel]")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-testid=panel-last-trick] [data-testid^=card-]:not([data-testid=card-tag])")).ToHaveCountAsync(4);
      }
      else
      {
        await Assertions.Expect(page.Locator("[data-testid=side-panel]")).ToBeHiddenAsync();
      }
    }, theme);
  }

  /// <summary>
  /// Trump on the table at the three viewports, in both themes: just named (an empty felt), a full four-card trick and
  /// the Hoss swap. The watermark stays mostly uncovered and paints over nothing; the side panel names trump in full.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task ShowTrumpOnTheFeltThroughATrickAndTheSwap(string theme)
  {
    using var api = app.Api();

    var (named, leader) = await IntoPlayAsync(api, ["One", "Pass", "Pass", "Pass"], plays: 0);
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"19-trump-named-{theme}", $"/games/{named}/play?playerId={leader}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("PICK A CARD TO PLAY");
      await Screens.AssertTrumpMarkClearAsync(page, "trump just named");
      await TrumpNamedInFullAsync(page);
    }, theme);

    var (full, next) = await IntoPlayAsync(api, ["One", "Pass", "Pass", "Pass"], plays: 4);
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"19-trump-full-trick-{theme}", $"/games/{full}/play?playerId={next}", async page =>
    {
      await Assertions.Expect(page.Locator(".felt [data-testid=trick-area] [data-place] .playing-card")).ToHaveCountAsync(4);
      await Screens.AssertTrumpMarkClearAsync(page, "a full four-card trick");
      await TrumpNamedInFullAsync(page);
    }, theme);

    var (swap, lone) = await IntoPlayAsync(api, ["Pass", "Pass", "Hoss", "Pass"], plays: 0);
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"19-trump-swap-{theme}", $"/games/{swap}/play?playerId={lone}", async page =>
    {
      await page.Locator("[data-testid=exchange-ask]").WaitForAsync();
      await Screens.AssertTrumpMarkClearAsync(page, "the Hoss swap");
    }, theme);
  }

  /// <summary>
  /// Clubs pressed into the felt mid-trick (two cards down), on a phone and a laptop, in both themes: the club is one
  /// outline, so the watermark has no hole in its middle and no darker or doubled seams where its lobes met.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task PressClubsIntoTheFeltAsOneShape(string theme)
  {
    using var api = app.Api();

    var (code, next) = await IntoPlayAsync(api, ["One", "Pass", "Pass", "Pass"], plays: 2, trump: "Clubs");
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"19-trump-clubs-{theme}", $"/games/{code}/play?playerId={next}", async page =>
    {
      await Assertions.Expect(page.Locator(".felt [data-testid=trick-area] [data-place] .playing-card")).ToHaveCountAsync(2);
      await Assertions.Expect(page.Locator("[data-testid=trump-mark]")).ToHaveAttributeAsync("data-suit", "Clubs");
      await Assertions.Expect(page.Locator("[data-testid=trump-mark] svg.suit-icon > *")).ToHaveCountAsync(1);
      await Screens.AssertTrumpMarkClearAsync(page, "clubs mid-trick");
    }, theme, viewports: [Screens.Viewports[0], Screens.Viewports[1]]);
  }

  /// <summary>The side panel's TRUMP fact shows its suit and the whole name ("Diamonds" was cut to "Diamo…" at 1280).</summary>
  private static async Task TrumpNamedInFullAsync(IPage page)
  {
    if (page.ViewportSize!.Width < 1024)
      return;
    var trump = page.Locator("[data-testid=panel-trump]");
    await Assertions.Expect(trump).ToHaveTextAsync("Spades");
    await Assertions.Expect(trump.Locator(".suit-icon")).ToHaveCountAsync(1);
    var cut = await trump.EvaluateAsync<bool>("e => [...e.querySelectorAll('*'), e].some(x => x.scrollWidth > x.clientWidth + 1)");
    cut.Should().BeFalse("the trump's name is not cut short");
  }

  [Fact]
  public async Task NeverPaintTheWoodenTableForANeonPlayer()
  {
    using var api = app.Api();
    var (code, viewer) = await IntoTheSecondTrickAsync(api);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    await context.AddInitScriptAsync("""
      localStorage.setItem('hoss-theme', 'neon');
      window.__themes = [];
      new MutationObserver(() => {
        const style = document.getElementById('hoss-theme');
        const primary = style && /--hoss-primary: ([^;]+);/.exec(style.textContent);
        if (primary && window.__themes[window.__themes.length - 1] !== primary[1]) window.__themes.push(primary[1]);
      }).observe(document, { childList: true, subtree: true, characterData: true });
      """);
    await SeatBook.RememberIn(context, $"/games/{code}/play?playerId={viewer}");
    var page = await context.NewPageAsync();

    await page.GotoAsync($"/games/{code}/play?playerId={viewer}");
    await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("PICK A CARD TO PLAY");

    var painted = await page.EvaluateAsync<string[]>("window.__themes");
    painted.Should().Equal("#FFE600");
  }

  /// <summary>
  /// Deals and bids (the first bidder bids one, the rest pass, spades are trump), then plays five cards,
  /// each the first card the server accepts from whoever's turn it is. Returns the code and the player
  /// whose turn it is in the second trick.
  /// </summary>
  internal static async Task<(int Code, int Viewer)> IntoTheSecondTrickAsync(HttpClient api)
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

    var order = Enumerable.Range(1, 4).Select(i => bySeat[(dealer + i) % 4]).ToArray();
    foreach (var (id, bid) in order.Zip(["One", "Pass", "Pass", "Pass"]))
      (await api.PostAsJsonAsync($"/api/games/{code}/players/{id}/bids", new { bid })).EnsureSuccessStatusCode();
    (await api.PostAsJsonAsync($"/api/games/{code}/players/{order[0]}/trump", new { suit = "Spades" })).EnsureSuccessStatusCode();

    for (var play = 0; play < 5; play++)
    {
      var player = bySeat[(await ReadAsync(await api.GetAsync($"/api/games/{code}"))).GetProperty("currentSeat").GetInt32()];
      var hand = (await ReadAsync(await api.GetAsync($"/api/games/{code}?playerId={player}"))).GetProperty("hand")
        .EnumerateArray().Select(c => c.GetString()!).ToList();
      var played = false;
      foreach (var card in hand)
      {
        var response = await api.PostAsJsonAsync($"/api/games/{code}/players/{player}/cards", new { card });
        if (response.StatusCode == HttpStatusCode.OK)
        {
          played = true;
          break;
        }
      }
      played.Should().BeTrue("someone always holds a legal card");
    }

    var viewer = bySeat[(await ReadAsync(await api.GetAsync($"/api/games/{code}"))).GetProperty("currentSeat").GetInt32()];
    return (code, viewer);
  }

  /// <summary>
  /// Deals, bids <paramref name="bids"/> in turn from the dealer's left, names spades for the bid winner, and plays
  /// <paramref name="plays"/> cards (the first each player may play). Returns the code and the player whose move it is.
  /// </summary>
  private static async Task<(int Code, int Viewer)> IntoPlayAsync(HttpClient api, string[] bids, int plays, string trump = "Spades")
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
    foreach (var bid in bids)
    {
      var bidder = bySeat[(await ReadAsync(await api.GetAsync($"/api/games/{code}"))).GetProperty("currentSeat").GetInt32()];
      (await api.PostAsJsonAsync($"/api/games/{code}/players/{bidder}/bids", new { bid })).EnsureSuccessStatusCode();
    }
    var winner = bySeat[(await ReadAsync(await api.GetAsync($"/api/games/{code}"))).GetProperty("currentSeat").GetInt32()];
    (await api.PostAsJsonAsync($"/api/games/{code}/players/{winner}/trump", new { suit = trump })).EnsureSuccessStatusCode();

    for (var play = 0; play < plays; play++)
    {
      var player = bySeat[(await ReadAsync(await api.GetAsync($"/api/games/{code}"))).GetProperty("currentSeat").GetInt32()];
      var hand = (await ReadAsync(await api.GetAsync($"/api/games/{code}?playerId={player}"))).GetProperty("hand")
        .EnumerateArray().Select(c => c.GetString()!).ToList();
      var played = false;
      foreach (var card in hand)
        if ((await api.PostAsJsonAsync($"/api/games/{code}/players/{player}/cards", new { card })).StatusCode == HttpStatusCode.OK)
        {
          played = true;
          break;
        }
      played.Should().BeTrue("someone always holds a legal card");
    }

    return (code, bySeat[(await ReadAsync(await api.GetAsync($"/api/games/{code}"))).GetProperty("currentSeat").GetInt32()]);
  }

  private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
  {
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadFromJsonAsync<JsonElement>();
  }
}
