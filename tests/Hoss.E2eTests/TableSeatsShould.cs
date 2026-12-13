using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Hoss.Features.GetGame;

namespace Hoss.E2eTests;

/// <summary>
/// The table as a table on a phone too: Alice's partner Carol across the top edge of the felt, Bob and Dave on its
/// left and right edges, every bid in a chip by its seat from bidding into the first trick, then a small "bid N" on
/// the winner's badge. Driven through the API; each stage is captured from Alice's seat at the three viewports in
/// both themes (30-33 in test-results/screenshots), and the seats are measured against the felt.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class TableSeatsShould(HossAppFixture app)
{
  private static readonly string[] Themes = ["wood", "neon"];

  // Where each seat (its badge, chip and card backs together) sits against the felt, as fractions of the felt's box
  // (0 = left/top edge, 1 = right/bottom).
  private const string Measure = """
    () => {
      const felt = document.querySelector('[data-testid=table]').getBoundingClientRect();
      const at = selector => {
        const parts = [...document.querySelector(selector).children].map(c => c.getBoundingClientRect()).filter(b => b.width > 0);
        const r = { left: Math.min(...parts.map(b => b.left)), right: Math.max(...parts.map(b => b.right)),
                    top: Math.min(...parts.map(b => b.top)), bottom: Math.max(...parts.map(b => b.bottom)) };
        r.width = r.right - r.left;
        r.height = r.bottom - r.top;
        return { x: (r.left + r.width / 2 - felt.left) / felt.width, y: (r.top + r.height / 2 - felt.top) / felt.height,
                 inside: r.left >= felt.left - 1 && r.right <= felt.right + 1 && r.top >= felt.top - r.height && r.bottom <= felt.bottom + r.height };
      };
      return {
        top: at('[data-testid=table-seat-top]'),
        left: at('[data-testid=table-seat-left]'),
        right: at('[data-testid=table-seat-right]'),
      };
    }
    """;

  [Fact]
  public async Task SeatThePartnerAcrossAndShowEveryBidByItsSeatAtEveryStage()
  {
    using var api = app.Api();
    var code = await CreateGameAsync(api);
    var ids = new Dictionary<int, int>();   // seat → player id
    foreach (var (name, team) in new[] { ("Alice", "NorthSouth"), ("Bob", "EastWest"), ("Carol", "NorthSouth"), ("Dave", "EastWest") })
    {
      var joined = await PostAsync(api, $"/api/games/{code}/players", new { name, team });
      ids[joined.GetProperty("seat").GetInt32()] = joined.GetProperty("playerId").GetInt32();
    }
    foreach (var id in ids.Values)
      await PostAsync(api, $"/api/games/{code}/players/{id}/ready", null);
    var game = await GameAsync(api, code);
    await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids[game.Dealer!.Value] });

    // Three bids in: a 2, a pass and a 3; the dealer bids last.
    foreach (var bid in new[] { "Two", "Pass", "Three" })
    {
      game = await GameAsync(api, code);
      await PostAsync(api, $"/api/games/{code}/players/{ids[game.CurrentSeat!.Value]}/bids", new { bid });
    }
    var alice = Table(code, ids[0]);
    await CaptureAsync("30-table-bidding", alice, async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=high-bid]")).ToContainTextAsync("HIGH BID 3");
      await Assertions.Expect(page.Locator("[data-testid^=bid-chip-] .bid")).ToHaveCountAsync(3);
    });

    game = await GameAsync(api, code);
    var bidder = game.CurrentSeat!.Value;
    await PostAsync(api, $"/api/games/{code}/players/{ids[bidder]}/bids", new { bid = "Four" });
    await CaptureAsync("31-table-trump", alice, async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=game]")).ToHaveAttributeAsync("data-stage", "SelectingTrump");
      await Assertions.Expect(page.Locator("[data-testid^=bid-chip-] .bid")).ToHaveCountAsync(4);
    });
    await CaptureAsync("31-table-trump-picker", Table(code, ids[bidder]), async page =>
    {
      await page.Locator("[data-testid=confirm-trump]").WaitForAsync();
      await Assertions.Expect(page.Locator("[data-testid^=bid-chip-] .bid")).ToHaveCountAsync(4);
    });

    await PostAsync(api, $"/api/games/{code}/players/{ids[bidder]}/trump", new { suit = "Spades" });
    await PlayCardsAsync(api, code, ids, 2);
    await CaptureAsync("32-table-first-trick", alice, async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=trick-area] [data-place] [data-testid^=card-]:not([data-testid=card-tag])")).ToHaveCountAsync(2);
      await Assertions.Expect(page.Locator("[data-testid^=bid-chip-] .bid")).ToHaveCountAsync(4);
    });

    await PlayCardsAsync(api, code, ids, 3);   // the first trick is taken, and the next one led
    await CaptureAsync("33-table-trick-play", alice, async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=won-bid]")).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("bid 4$"));
      await Assertions.Expect(page.Locator("[data-testid^=bid-chip-]")).ToHaveCountAsync(0);
    });
  }

  /// <summary>Captures the screen in both themes and checks the seats sit on the felt's edges: partner top, opponents on the sides.</summary>
  private async Task CaptureAsync(string step, string path, Func<IPage, Task> ready)
  {
    foreach (var theme in Themes)
      await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"{step}-{theme}", path, async page =>
      {
        await ready(page);
        var seats = await page.EvaluateAsync<JsonElement>(Measure);
        var (top, left, right) = (seats.GetProperty("top"), seats.GetProperty("left"), seats.GetProperty("right"));
        var at = $"{step} ({theme}, {page.ViewportSize!.Width}px)";
        top.GetProperty("x").GetDouble().Should().BeApproximately(.5, .05, $"the partner is centred across the table on {at}");
        top.GetProperty("y").GetDouble().Should().BeLessThan(.1, $"the partner sits on the top edge on {at}");
        left.GetProperty("x").GetDouble().Should().BeLessThan(.25, $"the left opponent sits on the left on {at}");
        right.GetProperty("x").GetDouble().Should().BeGreaterThan(.75, $"the right opponent sits on the right on {at}");
        left.GetProperty("y").GetDouble().Should().BeInRange(.3, .9, $"the left opponent sits on the side edge on {at}");
        right.GetProperty("y").GetDouble().Should().BeApproximately(left.GetProperty("y").GetDouble(), .02, $"the opponents face each other on {at}");
        if (page.ViewportSize.Width < 1024)
          foreach (var seat in new[] { top, left, right })
            seat.GetProperty("inside").GetBoolean().Should().BeTrue($"on a phone the seats are on the felt on {at}");
      }, theme);
  }

  /// <summary>Plays <paramref name="count"/> cards, each the first one its player may play.</summary>
  private static async Task PlayCardsAsync(HttpClient api, int code, IReadOnlyDictionary<int, int> ids, int count)
  {
    for (var i = 0; i < count; i++)
    {
      var seat = (await GameAsync(api, code)).CurrentSeat!.Value;
      var mine = await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}?playerId={ids[seat]}"));
      var played = false;
      foreach (var card in mine.Hand)
      {
        using var response = await api.PostAsJsonAsync($"/api/games/{code}/players/{ids[seat]}/cards", new { card });
        if (response.IsSuccessStatusCode)
        {
          played = true;
          break;
        }
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
      }
      played.Should().BeTrue($"seat {seat} holds a card it may play");
    }
  }

  private static string Table(int code, int playerId) => $"/games/{code}/play?playerId={playerId}";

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
