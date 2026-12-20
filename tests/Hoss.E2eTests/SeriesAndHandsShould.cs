using System.Net.Http.Json;
using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.JoinGame;
using Hoss.Features.Rematch;
using static Hoss.E2eTests.SummaryShould;

namespace Hoss.E2eTests;

/// <summary>
/// Tonight's series and SEE THE HANDS in a real browser, with both flags on. The players sit down and play through the
/// API as in <see cref="SummaryShould"/> (North-South bids one each hand, spades trump, the first card the server
/// accepts); browsers open the hand summary and its deal, then a rematch's lobby and its game-won screen, at the three
/// sizes, each without scrolling.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class SeriesAndHandsShould(HossAppFixture app)
{
  private const int MaxHands = 60;

  [Fact]
  public async Task ShowTheHandsOfAScoredHandBesideItsSummary()
  {
    using var flags = await app.WithFlagsAsync(HossFeatures.SeeTheHands);
    using var api = app.Api();
    var (code, ids) = await SitDownAsync(api);

    await PlayHandAsync(api, code, ids);

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "40-see-the-hands", $"/games/{code}/play?playerId={ids[0]}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=hand-summary]")).ToBeVisibleAsync();
      await page.ClickAsync("[data-testid=see-hands]");
      var sheet = page.Locator("[data-testid=deal-sheet]");
      await Assertions.Expect(sheet).ToBeVisibleAsync();
      await Assertions.Expect(sheet.Locator("[data-testid=deal-row]")).ToHaveCountAsync(4);
      await Assertions.Expect(sheet.Locator(".playing-card")).ToHaveCountAsync(24);
      await Assertions.Expect(page.Locator("[data-testid=deal-title]")).ToHaveTextAsync("HAND 1 AS DEALT");
      await Assertions.Expect(page.Locator("[data-testid=deal-close]")).ToBeInViewportAsync();
    });
  }

  [Fact]
  public async Task ShowTonightsSeriesOnTheRematchsLobbyAndItsEnd()
  {
    using var flags = await app.WithFlagsAsync(HossFeatures.Series);
    using var api = app.Api();
    var (first, ids) = await SitDownAsync(api);
    await PlayGameAsync(api, first, ids);

    var rematch = (await ReadAsync<RematchResponse>(await api.PostAsync($"/api/games/{first}/players/{ids[0]}/rematch", null)))
      .RematchGameId.ToString();
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "41-series-lobby", $"/games/{rematch}?playerId={ids[0]}", async page =>
      await Assertions.Expect(page.Locator("[data-testid=lobby-series]")).ToHaveTextAsync("GAME 2 · US 1 – THEM 0"));

    foreach (var id in ids.Values)
      (await api.PostAsync($"/api/games/{rematch}/players/{id}/ready", null)).EnsureSuccessStatusCode();
    await PlayGameAsync(api, rematch, ids);

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "42-series-game-won", $"/games/{rematch}/play?playerId={ids[1]}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=won-series]")).ToHaveTextAsync("GAME 2 · US 0 – THEM 2");   // Bob is East-West
      await Assertions.Expect(page.Locator("[data-testid=play-again]")).ToHaveTextAsync("PLAY GAME 3");
      await Assertions.Expect(page.Locator("[data-testid=play-again]")).ToBeInViewportAsync();
    });
  }

  /// <summary>A new game with Alice and Carol (North-South) and Bob and Dave (East-West), all ready. Seat → player id.</summary>
  private static async Task<(string Code, Dictionary<int, int> Ids)> SitDownAsync(HttpClient api)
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
    return (code, ids);
  }

  /// <summary>Hands until a team reaches 31 (North-South, who bid one every hand).</summary>
  private static async Task PlayGameAsync(HttpClient api, string code, IReadOnlyDictionary<int, int> ids)
  {
    for (var hand = 1; (await GameAsync(api, code)).Stage != GameStage.Finished; hand++)
    {
      hand.Should().BeLessThan(MaxHands);
      await PlayHandAsync(api, code, ids);
    }
  }
}
