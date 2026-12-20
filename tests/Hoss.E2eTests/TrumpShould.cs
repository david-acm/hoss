using System.Net.Http.Json;
using System.Text.Json;

namespace Hoss.E2eTests;

/// <summary>
/// The trump screen in a real browser: four players seated, readied, dealt and bid through the API (the
/// smoke test covers the lobby screens), then the bid winner names trump on the table while the others
/// see who is naming it. Screenshots at the three viewports fail if a screen scrolls.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class TrumpShould(HossAppFixture app)
{
  [Fact]
  public async Task LetTheBidWinnerNameTrumpWhileTheOthersWatch()
  {
    using var api = app.Api();
    var (code, ids) = await DealAndBidAsync(api);
    var (winner, other) = (ids[0], ids[1]);

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "05-trump-naming", $"/games/{code}/play?playerId={winner}", async page =>
    {
      await page.ClickAsync("[data-testid=trump-suit-Hearts]");
      await Assertions.Expect(page.Locator("[data-testid=confirm-trump]")).ToContainTextAsync("HEARTS");
    });

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "06-trump-waiting", $"/games/{code}/play?playerId={other}", page =>
      Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("^Waiting for .+ to name trump$")));

    var chooser = await OpenAsync(code, winner);
    var watcher = await OpenAsync(code, other);
    await Assertions.Expect(chooser.Locator("[data-testid=status]")).ToHaveTextAsync("NAME TRUMP");
    await Assertions.Expect(chooser.Locator("[data-testid=hand] [data-testid^=card-]")).ToHaveCountAsync(6);
    await Assertions.Expect(watcher.Locator("[data-testid=trump-suit-Hearts]")).ToHaveCountAsync(0);

    await chooser.ClickAsync("[data-testid=trump-suit-Spades]");
    await chooser.ClickAsync("[data-testid=confirm-trump]");

    await Assertions.Expect(chooser.Locator("[data-testid=trump-mark]")).ToHaveAttributeAsync("aria-label", "Spades is trump");
    await Assertions.Expect(watcher.Locator("[data-testid=trump-mark]")).ToHaveAttributeAsync("aria-label", "Spades is trump");
  }

  /// <summary>
  /// A game in SelectingTrump: the first bidder (left of the dealer) bids one and the rest pass. Returns the
  /// code and the player ids in bidding order, so the first is the bid winner.
  /// </summary>
  private static async Task<(int Code, int[] Ids)> DealAndBidAsync(HttpClient api)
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

    return (code, order);
  }

  private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
  {
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadFromJsonAsync<JsonElement>();
  }

  private async Task<IPage> OpenAsync(int code, int playerId)
  {
    var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    await SeatBook.RememberIn(context, $"/games/{code}/play?playerId={playerId}");
    var page = await context.NewPageAsync();
    await page.GotoAsync($"/games/{code}/play?playerId={playerId}");
    await page.Locator("[data-testid=trump-choice]").WaitForAsync();
    return page;
  }
}
