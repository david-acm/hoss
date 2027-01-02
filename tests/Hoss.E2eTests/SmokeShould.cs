using System.Net.Http.Json;
using System.Text.RegularExpressions;

namespace Hoss.E2eTests;

/// <summary>
/// The smoke path through the real host in a real browser: landing → PLAY WITH FRIENDS (the host is seated) → three
/// more players join by code → everyone readies up → everyone lands on the table → the dealer deals → (bidding and trump through
/// the API until their screens exist) → the first player plays a legal card, and the others see it.
/// Each player is a separate browser context (its own circuit); the other players' pages only change
/// through the SignalR push.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class SmokeShould(HossAppFixture app)
{
  [Fact]
  public async Task CreateJoinReadyUpDealAndPlayACard()
  {
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "01-landing", "/", async page =>
    {
      await page.ReachTheLandingAsync();
      await page.Locator("input[placeholder='Your name']").FillAsync("Alice");
      await Assertions.Expect(page.Locator("[data-testid=play-friends]")).ToBeEnabledAsync();
      await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeEnabledAsync();
    });

    var alice = await NewPlayerAsync();
    await alice.GotoAsync("/");
    await alice.ReachTheLandingAsync();
    await alice.Locator("input[placeholder='Your name']").FillAsync("Alice");
    await alice.ClickAsync("[data-testid=play-friends]");   // opens the table and seats Alice on North-South
    await alice.WaitForURLAsync(new Regex(@"/games/\d+\?playerId=\d+$"));
    var code = (await alice.Locator("[data-testid=game-code]").TextContentAsync())!.Trim();
    await Assertions.Expect(alice.Locator("[data-testid=seat-0]")).ToContainTextAsync("Alice (you)");

    await SeatBook.LearnAsync(alice);
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "02a-lobby-host", new Uri(alice.Url).PathAndQuery, page =>
      Assertions.Expect(page.Locator("[data-testid=copy-link]")).ToBeVisibleAsync());

    var bob = await EnterByCodeAsync("Bob", code);
    await JoinAsync(bob, "Bob", "EastWest", seat: 1);
    await Assertions.Expect(alice.Locator("[data-testid=seat-1]")).ToContainTextAsync("Bob");

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "02-lobby-joining", $"/games/{code}", async page =>
    {
      await page.Locator("[data-testid=seat-1]", new() { HasText = "Bob" }).WaitForAsync();
      await page.Locator("input[placeholder='Your name']").FillAsync("Carol");
      await Assertions.Expect(page.Locator("[data-testid=join-NorthSouth]")).ToBeEnabledAsync();
    });

    var carol = await EnterByCodeAsync("Carol", code);
    await JoinAsync(carol, "Carol", "NorthSouth", seat: 2);
    var dave = await EnterByCodeAsync("Dave", code);
    await JoinAsync(dave, "Dave", "EastWest", seat: 3);

    var players = new[] { alice, bob, carol, dave };
    foreach (var player in players[..^1])
    {
      await player.ClickAsync("[data-testid=ready]");
      await Assertions.Expect(player.Locator("[data-testid=ready]")).ToHaveTextAsync("You're ready");
    }

    await dave.ClickAsync("[data-testid=ready]");

    // Everyone ready: every page moves to the table on its own (Alice's through the push).
    foreach (var player in players)
      await Assertions.Expect(player).ToHaveURLAsync(new Regex($@"/games/{code}/play\?playerId=\d+$"));
    var ids = new Dictionary<string, int>();
    foreach (var (name, page) in new[] { ("Alice", alice), ("Bob", bob), ("Carol", carol), ("Dave", dave) })
    {
      ids[name] = int.Parse(Regex.Match(page.Url, @"playerId=(\d+)").Groups[1].Value);
      await SeatBook.LearnAsync(page);
    }

    // Seat 1 (Bob) deals the first hand.
    await Assertions.Expect(alice.Locator("[data-testid=status]")).ToHaveTextAsync("Waiting for Bob to deal");
    await bob.ClickAsync("[data-testid=deal]");
    await Assertions.Expect(alice.Locator("[data-testid=game]")).ToHaveAttributeAsync("data-stage", "Bidding");
    await Assertions.Expect(alice.Locator(Selectors.HandCards)).ToHaveCountAsync(6);

    // Bidding and trump have no screens yet: Carol (left of the dealer) bids 1, the rest pass, Carol names spades.
    using var api = app.Api();
    foreach (var (name, bid) in new[] { ("Carol", "One"), ("Dave", "Pass"), ("Alice", "Pass"), ("Bob", "Pass") })
      (await api.PostAsJsonAsync($"/api/games/{code}/players/{ids[name]}/bids", new { bid })).EnsureSuccessStatusCode();
    (await api.PostAsJsonAsync($"/api/games/{code}/players/{ids["Carol"]}/trump", new { suit = "Spades" })).EnsureSuccessStatusCode();

    // Carol leads (she won the bid): select a card, then PLAY.
    await Assertions.Expect(carol.Locator("[data-testid=status]")).ToHaveTextAsync("PICK A CARD TO PLAY");
    var first = carol.Locator("[data-testid=hand] button[data-testid^=card-]").First;
    var card = (await first.GetAttributeAsync("data-testid"))!;
    await first.ClickAsync();
    await Assertions.Expect(carol.Locator("[data-testid=play]")).ToBeEnabledAsync();
    await carol.ClickAsync("[data-testid=play]");

    await Assertions.Expect(carol.Locator($"[data-testid=trick-bottom] [data-testid={card}]")).ToBeVisibleAsync();
    await Assertions.Expect(carol.Locator($"[data-testid=hand] [data-testid={card}]")).ToHaveCountAsync(0);
    await Assertions.Expect(dave.Locator($"[data-testid=trick-right] [data-testid={card}]")).ToBeVisibleAsync();
    await Assertions.Expect(dave.Locator("[data-testid=status]")).ToHaveTextAsync("PICK A CARD TO PLAY");
    await Assertions.Expect(alice.Locator($"[data-testid=trick-top] [data-testid={card}]")).ToBeVisibleAsync();

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "03-table-your-turn", $"/games/{code}/play?playerId={ids["Dave"]}", page =>
      Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("PICK A CARD TO PLAY"));

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "04-table-game-info", $"/games/{code}/play?playerId={ids["Alice"]}", async page =>
    {
      await page.Locator("[data-testid=trick-top] [data-testid^=card-]").WaitForAsync();
      await page.ClickAsync("[data-testid=game-info]");
      await Assertions.Expect(page.Locator("[data-testid=game-info-sheet]")).ToBeVisibleAsync();
    });
  }

  private async Task<IPage> NewPlayerAsync()
  {
    var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    await SmokeDevice.HoldAsync(context);   // the live run's players stay out of the launch scorecard
    return await context.NewPageAsync();
  }

  private async Task<IPage> EnterByCodeAsync(string name, string code)
  {
    var page = await NewPlayerAsync();
    await page.GotoAsync("/");
    await page.ReachTheLandingAsync();
    await page.Locator("input[placeholder='Your name']").FillAsync(name);
    await page.Locator("#code").FillAsync(code);   // the sixth digit joins
    await page.WaitForURLAsync($"**/games/{code}");
    return page;
  }

  private static async Task JoinAsync(IPage page, string name, string team, int seat)
  {
    await page.ClickAsync($"[data-testid=join-{team}]");
    await Assertions.Expect(page.Locator($"[data-testid=seat-{seat}]")).ToContainTextAsync($"{name} (you)");
  }
}
