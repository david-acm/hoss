using System.Text.RegularExpressions;

namespace Hoss.E2eTests;

/// <summary>
/// Leaving a game and coming back, in real browsers: four people play; one leaves with the table's Leave game button (beside the ⓘ) and the
/// table stops at their move; another gives the seat to an Easy bot, which bids for it; the one who left reopens
/// the game and takes the seat back. Screenshots of the waiting table and the way back, in both themes.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class LeaveGameShould(HossAppFixture app)
{
  [Fact]
  public async Task PauseForTheEmptySeatLetABotTakeItAndGiveItBack()
  {
    var (code, pages, ids) = await SeatFourAndDealAsync();
    var (alice, carol, dave) = (pages["Alice"], pages["Carol"], pages["Dave"]);

    // Bob dealt, so Carol bids first. She leaves instead.
    await Assertions.Expect(carol.Locator("[data-testid=status]")).ToHaveTextAsync("YOUR BID");
    // The Leave game button beside the ⓘ, and its question fully in view, at every size (the short phones too).
    var sizes = Screens.Viewports.Concat(Screens.Phones).ToArray();
    foreach (var theme in new[] { "wood", "neon" })
    {
      await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"18-leave-button-{theme}", $"/games/{code}/play?playerId={ids["Carol"]}", page =>
        Assertions.Expect(page.Locator("[data-testid=leave-game]")).ToBeInViewportAsync(new() { Ratio = 1 }), theme, viewports: sizes);
      await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"19-leave-confirm-{theme}", $"/games/{code}/play?playerId={ids["Carol"]}", async page =>
      {
        await page.ClickAsync("[data-testid=leave-game]");
        await Assertions.Expect(page.Locator("[data-testid=leave-confirm-text]")).ToBeInViewportAsync(new() { Ratio = 1 });
        await Assertions.Expect(page.Locator("[data-testid=leave-confirm]")).ToBeInViewportAsync(new() { Ratio = 1 });
        await Assertions.Expect(page.Locator("[data-testid=leave-cancel]")).ToBeInViewportAsync(new() { Ratio = 1 });
      }, theme, viewports: sizes);
    }
    await carol.ClickAsync("[data-testid=leave-game]");
    await Assertions.Expect(carol.Locator("[data-testid=leave-confirm-text]")).ToContainTextAsync("Leave the game?");
    await carol.ClickAsync("[data-testid=leave-confirm]");
    await carol.WaitForURLAsync(new Regex(@"/$"));

    // The table waits at Carol's move; Alice sees the seat LEFT with the way to fill it.
    await Assertions.Expect(alice.Locator("[data-testid=status]")).ToHaveTextAsync("CAROL LEFT · WAITING FOR A BOT");
    await Assertions.Expect(alice.Locator("[data-testid=table-seat-top] [data-testid=left-tag]")).ToHaveTextAsync("LEFT");
    var alicePath = $"/games/{code}/play?playerId={ids["Alice"]}";
    var carolPath = $"/games/{code}/play?playerId={ids["Carol"]}";
    foreach (var theme in new[] { "wood", "neon" })
    {
      await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"20-seat-left-{theme}", alicePath, page =>
        Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("CAROL LEFT · WAITING FOR A BOT"), theme);
      await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"21-replace-with-bot-{theme}", alicePath, async page =>
      {
        await page.ClickAsync("[data-testid=replace-seat-2]");
        await Assertions.Expect(page.Locator("[data-testid=replace-level]")).ToHaveCountAsync(2);
      }, theme);
      await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"22-come-back-{theme}", carolPath, page =>
        Assertions.Expect(page.Locator("[data-testid=come-back]")).ToHaveTextAsync("COME BACK TO YOUR SEAT"), theme);
    }

    // Alice gives the seat to an Easy bot: it bids for Carol, and the table moves on.
    await alice.ClickAsync("[data-testid=replace-seat-2]");
    await alice.ClickAsync("[data-testid=replace-level] >> text=EASY");
    await Assertions.Expect(alice.Locator("[data-testid=table-seat-top] [data-testid=bot-marker]")).ToBeVisibleAsync();
    await Assertions.Expect(alice.Locator("[data-testid=bid-top] .bid-card .value"))
      .ToHaveTextAsync(new Regex("^(PASS|\\d|HOSS)$"), new() { Timeout = 15_000 });
    await Assertions.Expect(dave.Locator("[data-testid=status]")).Not.ToHaveTextAsync(new Regex("CAROL"));

    // Carol reopens the game: the bot has her seat, and she takes it back with its cards.
    await carol.GotoAsync(carolPath);
    await Assertions.Expect(carol.Locator("[data-testid=status]")).ToHaveTextAsync(new Regex("^YOU LEFT · .+ PLAYS YOUR SEAT$"));
    foreach (var theme in new[] { "wood", "neon" })
      await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"23-come-back-after-bot-{theme}", carolPath, page =>
        Assertions.Expect(page.Locator("[data-testid=come-back]")).ToBeVisibleAsync(), theme);
    await carol.ClickAsync("[data-testid=come-back]");

    await Assertions.Expect(carol.Locator("[data-testid=hand] [data-testid^=card-]")).ToHaveCountAsync(6);
    await Assertions.Expect(carol.Locator("[data-testid=come-back]")).ToHaveCountAsync(0);
    await Assertions.Expect(alice.Locator("[data-testid=table-seat-top] [data-testid=bot-marker]")).ToHaveCountAsync(0);
    await Assertions.Expect(alice.Locator("[data-testid=table-seat-top] .name")).ToHaveTextAsync("Carol");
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

    // One at a time: two ready-ups landing together on the stream make one of them a 409.
    foreach (var page in pages.Values.SkipLast(1))
    {
      await page.ClickAsync("[data-testid=ready]");
      await Assertions.Expect(page.Locator("[data-testid=ready]")).ToHaveTextAsync(new Regex("You're ready", RegexOptions.IgnoreCase));
    }
    await pages.Values.Last().ClickAsync("[data-testid=ready]");

    var ids = new Dictionary<string, int>();
    foreach (var (name, page) in pages)
    {
      await Assertions.Expect(page).ToHaveURLAsync(new Regex($@"/games/{code}/play\?playerId=\d+$"));
      ids[name] = int.Parse(Regex.Match(page.Url, @"playerId=(\d+)").Groups[1].Value);
      await SeatBook.LearnAsync(page);
    }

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
