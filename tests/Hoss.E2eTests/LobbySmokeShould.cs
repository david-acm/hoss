namespace Hoss.E2eTests;

/// <summary>
/// The smoke path through the real host in a real browser: landing → create → four players join by
/// code → everyone readies up. Each player is a separate browser context (its own circuit). The
/// assertions read each
/// player's view right after that player acts, and Alice's page (which never refreshes itself after
/// joining) proves the SignalR push reaches everyone else.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class LobbySmokeShould(HossAppFixture app)
{
  [Fact]
  public async Task CreateJoinFourPlayersAndReadyEveryoneUp()
  {
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "01-landing", "/", async page =>
    {
      await page.Locator("input[placeholder='Your name']").FillAsync("Alice");
      await Assertions.Expect(page.Locator("[data-testid=create-game]")).ToBeEnabledAsync();
    });

    var alice = await NewPlayerAsync();
    await alice.GotoAsync("/");
    await alice.Locator("input[placeholder='Your name']").FillAsync("Alice");
    await alice.ClickAsync("[data-testid=create-game]");
    await alice.WaitForURLAsync(new System.Text.RegularExpressions.Regex(@"/games/\d+$"));
    var code = (await alice.Locator("[data-testid=game-code]").TextContentAsync())!.Trim();
    await JoinAsync(alice, "Alice", "NorthSouth", seat: 0);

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

    foreach (var player in new[] { alice, bob, carol, dave })
    {
      await player.ClickAsync("[data-testid=ready]");
      await Assertions.Expect(player.Locator("[data-testid=ready]")).ToHaveTextAsync("You're ready");
    }

    await Assertions.Expect(dave.Locator("[data-testid=status]")).ToHaveTextAsync("Everyone's ready!");
    await Assertions.Expect(dave.Locator("[data-testid=ready-chip]", new() { HasText = "Not ready" })).ToHaveCountAsync(0);
    await Assertions.Expect(alice.Locator("[data-testid=status]")).ToHaveTextAsync("Everyone's ready!");

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "03-lobby-ready", $"/games/{code}?playerId=4", page =>
      Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("Everyone's ready!"));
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
