using System.Net.Http.Json;
using System.Text.Json;

namespace Hoss.E2eTests;

/// <summary>
/// The iOS app's haptics path, everything but UIKit, in a real browser against the real host: the host passes a haptics
/// hook (as Hoss.Shell does, <c>NativeHaptics</c>), <c>Layout/HostHaptics</c> registers the relay with hoss-feedback.js,
/// the table sends its cue and the module hands each due pattern back to the host. The owner felt nothing in a whole
/// TestFlight game; this pins that the patterns do leave the page, so a silent phone is down to the native side.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class NativeHapticsShould(HossAppFixture app)
{
  [Fact]
  public async Task HandTheHostYourTurnWhenYourMoveArrives()
  {
    using var api = app.Api();
    var table = await DealtAsync(api);
    var bidder = table.BySeat[(table.Dealer + 1) % 4];
    var next = table.BySeat[(table.Dealer + 2) % 4];

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, "30-haptics-turn", table.Path(next), async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync($"Waiting for {table.Names[bidder]} to bid");
      HossAppFixture.Felt.Clear();

      (await api.PostAsJsonAsync($"/api/games/{table.Code}/players/{bidder}/bids", new { bid = "One" })).EnsureSuccessStatusCode();

      await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("YOUR BID");
      await UntilAsync(() => HossAppFixture.Felt.Contains("turn"));
      HossAppFixture.Felt.Should().Contain("turn", "the table hands your move's pattern to the host's haptics");
    }, viewports: [Screens.Viewports[0]]);
  }

  // The relay is called from the page, outside any request the test can await: poll (never a fixed sleep).
  private static async Task UntilAsync(Func<bool> done)
  {
    var deadline = DateTime.UtcNow.AddSeconds(10);
    while (!done() && DateTime.UtcNow < deadline)
      await Task.Delay(50);
  }

  private sealed record Table(int Code, int Dealer, Dictionary<int, int> BySeat, Dictionary<int, string> Names)
  {
    public string Path(int player) => $"/games/{Code}/play?playerId={player}";
  }

  private static async Task<Table> DealtAsync(HttpClient api)
  {
    var code = (await ReadAsync(await api.PostAsync("/api/games", content: null))).GetProperty("gameId").GetInt32();
    var bySeat = new Dictionary<int, int>();
    var names = new Dictionary<int, string>();
    foreach (var (name, team) in new[] { ("Alice", "NorthSouth"), ("Bob", "EastWest"), ("Carol", "NorthSouth"), ("Dave", "EastWest") })
    {
      var joined = await ReadAsync(await api.PostAsJsonAsync($"/api/games/{code}/players", new { name, team }));
      var id = joined.GetProperty("playerId").GetInt32();
      bySeat[joined.GetProperty("seat").GetInt32()] = id;
      names[id] = name;
    }
    foreach (var id in bySeat.Values)
      (await api.PostAsync($"/api/games/{code}/players/{id}/ready", content: null)).EnsureSuccessStatusCode();

    var dealer = (await ReadAsync(await api.GetAsync($"/api/games/{code}"))).GetProperty("dealer").GetInt32();
    (await api.PostAsJsonAsync($"/api/games/{code}/hands", new { playerId = bySeat[dealer] })).EnsureSuccessStatusCode();
    return new Table(code, dealer, bySeat, names);
  }

  private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
  {
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadFromJsonAsync<JsonElement>();
  }
}
