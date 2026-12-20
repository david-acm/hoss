using System.Net.Http.Json;
using System.Text.Json;

namespace Hoss.E2eTests;

/// <summary>
/// The Hoss swap in a real browser: the lobby, the deal, the bids and trump go through the API (their
/// screens are elsewhere). Ana (seat 0) calls Hoss and names spades; she asks Cy (seat 2, sitting out) for
/// his best spade (the ask defaults to trump) while giving up a card (the E2E deal is seeded, #122: Cy holds spades, so his best one is suggested and
/// GIVE is ready), Cy gives a card, and Ana sees it in her hand tagged FROM CY.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class HossSwapShould(HossAppFixture app)
{
  [Fact]
  public async Task AskAndGiveUpACardInOneMoveThenReceiveThePartnersCard()
  {
    using var api = app.Api();
    var (code, ids) = await HossDeclaredAsync(api);

    var waitingAt = $"/games/{code}/play?playerId={ids["Ben"]}";
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "05-hoss-swap-waiting", waitingAt, page =>
      Assertions.Expect(page.Locator("[data-testid=exchange-waiting]")).ToContainTextAsync("ANA PLAYS ALONE"));

    var askAt = $"/games/{code}/play?playerId={ids["Ana"]}";
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "05-hoss-swap-ask", askAt, async page =>
    {
      // The ask is the best trump unless Ana asks for something else: she only picks the card to give up.
      await Assertions.Expect(page.Locator("[data-testid=swap-ask]")).ToContainTextAsync("ASK CY FOR THE BEST");
      await page.Locator("[data-testid=hand] button[data-testid^=card-]").Last.ClickAsync();
      await Assertions.Expect(page.Locator("[data-testid=swap]")).ToContainTextAsync("ASK FOR BEST ♠︎ & GIVE UP");
    });

    var ana = await OpenAsync(askAt);
    var cy = await OpenAsync($"/games/{code}/play?playerId={ids["Cy"]}");
    await Assertions.Expect(cy.Locator("[data-testid=exchange-waiting]")).ToContainTextAsync("Deciding on a swap with you");

    var discard = ana.Locator("[data-testid=hand] button[data-testid^=card-]").Last;
    var discarded = (await discard.GetAttributeAsync("data-testid"))!;
    await discard.ClickAsync();
    await ana.ClickAsync("[data-testid=swap]");

    // Cy's page moves on through the push alone.
    await Assertions.Expect(cy.Locator("[data-testid=exchange-give]")).ToContainTextAsync("ANA ASKS FOR");
    await Assertions.Expect(cy.Locator("[data-testid=exchange-give] .suit-chip")).ToHaveAttributeAsync("aria-label", "spades");
    await Assertions.Expect(ana.Locator("[data-testid=hand] .playing-card")).ToHaveCountAsync(5);
    await Assertions.Expect(ana.Locator($"[data-testid=hand] [data-testid={discarded}]")).ToHaveCountAsync(0);

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "06-partner-gives", $"/games/{code}/play?playerId={ids["Cy"]}", page =>
      Assertions.Expect(page.Locator("[data-testid=give]")).ToBeEnabledAsync());

    var gift = cy.Locator("[data-testid=hand] button[data-testid^=card-]").First;
    var given = (await gift.GetAttributeAsync("data-testid"))!;
    await gift.ClickAsync();
    await cy.ClickAsync("[data-testid=give]");

    await Assertions.Expect(ana.Locator("[data-testid=hand] .playing-card")).ToHaveCountAsync(6);
    await Assertions.Expect(ana.Locator($"[data-testid=hand] [data-testid={given}] [data-testid=card-tag]")).ToHaveTextAsync("FROM CY");
    await Assertions.Expect(cy.Locator("[data-testid=status]")).ToHaveTextAsync("YOU SIT OUT THIS HAND");
  }

  [Fact]
  public async Task DealTheSameCardsInEveryGame()
  {
    // The swap screens above depend on who holds what (#122): the E2E host deals one seeded deck, whatever ran before.
    using var api = app.Api();
    var (first, firstIds) = await HossDeclaredAsync(api);
    var (second, secondIds) = await HossDeclaredAsync(api);

    foreach (var name in new[] { "Ana", "Ben", "Cy", "Dee" })
      (await HandAsync(api, second, secondIds[name])).Should().Equal(await HandAsync(api, first, firstIds[name]), $"{name}'s cards");
  }

  private static async Task<string[]> HandAsync(HttpClient api, int code, int playerId)
  {
    var game = await api.GetFromJsonAsync<JsonElement>($"/api/games/{code}?playerId={playerId}");
    return [.. game.GetProperty("hand").EnumerateArray().Select(card => card.GetString()!)];
  }

  private async Task<IPage> OpenAsync(string path)
  {
    var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    await SeatBook.RememberIn(context, path);
    var page = await context.NewPageAsync();
    await page.GotoAsync(path);
    await page.Locator("[data-testid=status]").WaitForAsync();
    return page;
  }

  /// <summary>Four players sit down and ready up; Ben (seat 1) deals; Cy and Dee pass, Ana calls Hoss, Ben passes; Ana names spades.</summary>
  private static async Task<(int Code, Dictionary<string, int> Ids)> HossDeclaredAsync(HttpClient api)
  {
    var code = (await PostAsync(api, "/api/games", null)).GetProperty("gameId").GetInt32();

    var ids = new Dictionary<string, int>();
    foreach (var (name, team) in new[] { ("Ana", "NorthSouth"), ("Ben", "EastWest"), ("Cy", "NorthSouth"), ("Dee", "EastWest") })
      ids[name] = (await PostAsync(api, $"/api/games/{code}/players", new { name, team })).GetProperty("playerId").GetInt32();
    foreach (var id in ids.Values)
      await PostAsync(api, $"/api/games/{code}/players/{id}/ready", null);

    await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids["Ben"] });
    foreach (var (name, bid) in new[] { ("Cy", "Pass"), ("Dee", "Pass"), ("Ana", "Hoss"), ("Ben", "Pass") })
      await PostAsync(api, $"/api/games/{code}/players/{ids[name]}/bids", new { bid });
    await PostAsync(api, $"/api/games/{code}/players/{ids["Ana"]}/trump", new { suit = "Spades" });

    return (code, ids);
  }

  private static async Task<JsonElement> PostAsync(HttpClient api, string path, object? body)
  {
    using var response = body is null ? await api.PostAsync(path, null) : await api.PostAsJsonAsync(path, body);
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadFromJsonAsync<JsonElement>();
  }
}
