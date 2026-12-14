using System.Text.RegularExpressions;

namespace Hoss.E2eTests;

/// <summary>
/// Bidding through the real host in a real browser: four players sit down and ready up, the dealer deals,
/// and the bids go round on the bid pad — each page following the others through the SignalR push —
/// until the dealer's bid wins and the table moves on to naming trump.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class BiddingShould(HossAppFixture app)
{
  [Fact]
  public async Task BidRoundTheTableFromTheBidPad()
  {
    var (code, pages, ids) = await SeatFourAndDealAsync();
    var (alice, bob, carol, dave) = (pages["Alice"], pages["Bob"], pages["Carol"], pages["Dave"]);

    // Bob deals, so Carol bids first and Bob bids last.
    await Assertions.Expect(carol.Locator("[data-testid=status]")).ToHaveTextAsync("YOUR BID");
    await Assertions.Expect(alice.Locator("[data-testid=status]")).ToHaveTextAsync("Waiting for Carol to bid");
    await Assertions.Expect(alice.Locator("[data-testid=bid-pad]")).ToHaveCountAsync(0);
    await carol.ClickAsync("[data-testid=bid-Two]");

    await Assertions.Expect(dave.Locator("[data-testid=status]")).ToHaveTextAsync("YOUR BID");
    await Assertions.Expect(dave.Locator("[data-testid=bid-Two]")).ToBeDisabledAsync();
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "05-bidding-waiting", $"/games/{code}/play?playerId={ids["Alice"]}", page =>
      Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("Waiting for Dave to bid"));
    await dave.ClickAsync("[data-testid=bid-Pass]");

    await Assertions.Expect(alice.Locator("[data-testid=status]")).ToHaveTextAsync("YOUR BID");
    await alice.ClickAsync("[data-testid=bid-Three]");

    await Assertions.Expect(bob.Locator("[data-testid=status]")).ToHaveTextAsync("YOUR BID");
    await Assertions.Expect(bob.Locator("[data-testid=bid-right] .bid-card.high .value")).ToHaveTextAsync("3");
    await Assertions.Expect(bob.Locator("[data-testid=bid-right] .label")).ToHaveTextAsync("ALICE");
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "06-bidding-your-bid", $"/games/{code}/play?playerId={ids["Bob"]}", page =>
      Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("YOUR BID"));
    await bob.ClickAsync("[data-testid=bid-Four]");

    // The dealer's 4 wins: every page leaves bidding for naming trump.
    foreach (var page in pages.Values)
      await Assertions.Expect(page.Locator("[data-testid=game]")).ToHaveAttributeAsync("data-stage", "SelectingTrump");
    await Assertions.Expect(alice.Locator("[data-testid=bid-collect]")).ToHaveAttributeAsync("data-collect-to", "left");
    await Assertions.Expect(bob.Locator("[data-testid=status]")).ToHaveTextAsync("NAME TRUMP");
  }

  private async Task<(string Code, Dictionary<string, IPage> Pages, Dictionary<string, int> Ids)> SeatFourAndDealAsync()
  {
    var alice = await NewPlayerAsync();
    await alice.GotoAsync("/");
    await alice.Locator("input[placeholder='Your name']").FillAsync("Alice");
    await alice.ClickAsync("[data-testid=play-friends]");   // opens the table and seats Alice on North-South
    await alice.WaitForURLAsync(new Regex(@"/games/\d+\?playerId=\d+$"));
    var code = (await alice.Locator("[data-testid=game-code]").TextContentAsync())!.Trim();
    await Assertions.Expect(alice.Locator("[data-testid=seat-0]")).ToContainTextAsync("Alice (you)");

    var pages = new Dictionary<string, IPage> { ["Alice"] = alice };
    foreach (var (name, team, seat) in new[] { ("Bob", "EastWest", 1), ("Carol", "NorthSouth", 2), ("Dave", "EastWest", 3) })
    {
      pages[name] = await EnterByCodeAsync(name, code);
      await JoinAsync(pages[name], name, team, seat);
    }

    foreach (var page in pages.Values)
      await page.ClickAsync("[data-testid=ready]");

    var ids = new Dictionary<string, int>();
    foreach (var (name, page) in pages)
    {
      await Assertions.Expect(page).ToHaveURLAsync(new Regex($@"/games/{code}/play\?playerId=\d+$"));
      ids[name] = int.Parse(Regex.Match(page.Url, @"playerId=(\d+)").Groups[1].Value);
      await SeatBook.LearnAsync(page);
    }

    // Seat 1 (Bob) deals the first hand.
    await pages["Bob"].ClickAsync("[data-testid=deal]");
    foreach (var page in pages.Values)
      await Assertions.Expect(page.Locator("[data-testid=bidding]")).ToBeVisibleAsync();
    return (code, pages, ids);
  }

  private async Task<IPage> NewPlayerAsync()
  {
    var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    return await context.NewPageAsync();
  }

  private async Task<IPage> EnterByCodeAsync(string name, string code)
  {
    var page = await NewPlayerAsync();
    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync(name);
    await page.ClickAsync("[data-testid=show-join]");
    await page.Locator("input[placeholder='Game code']").FillAsync(code);
    await page.ClickAsync("[data-testid=join-by-code]");
    await page.WaitForURLAsync($"**/games/{code}");
    return page;
  }

  private static async Task JoinAsync(IPage page, string name, string team, int seat)
  {
    await page.ClickAsync($"[data-testid=join-{team}]");
    await Assertions.Expect(page.Locator($"[data-testid=seat-{seat}]")).ToContainTextAsync($"{name} (you)");
  }
}
