using System.Text.RegularExpressions;

namespace Hoss.E2eTests;

/// <summary>
/// A player who minimizes or closes the game for too long has left it (docs/away.md), in a real browser: they find the table as after
/// the Leave game button, with the way back to their seat. A shorter absence changes nothing.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class AwayShould(HossAppFixture app)
{
  private const string ComeBack = "[data-testid=come-back]";

  // Bot tables get random deals in E2E, so the first move can also be the card a bot partner who went Hoss asked for.
  private static readonly Regex MyTurn = new("^(YOUR BID|PICK A CARD TO PLAY|GIVE A CARD TO .+)$");

  [Fact]
  public async Task LeaveTheGameForAPlayerWhoMinimizedOrClosedItAndOfferTheSeatBack()
  {
    using var limit = app.WithAwaySeconds(3);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("Alice");
    await page.ClickAsync("[data-testid=play-bots]");
    await page.ClickAsync("[data-testid=bot-level-Easy]");
    await Assertions.Expect(page).ToHaveURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"), new() { Timeout = 15_000 });
    await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync(MyTurn, new() { Timeout = 30_000 });
    var table = new Uri(page.Url).PathAndQuery;

    // A glance at a message: back at once, and still at the table when the time would have been up.
    await MinimizeAsync(page, true);
    await MinimizeAsync(page, false);
    await page.WaitForTimeoutAsync(4_000);
    await Assertions.Expect(page.Locator(ComeBack)).ToHaveCountAsync(0);

    // Away for longer: the seat was left, and one tap has it back.
    await MinimizeAsync(page, true);
    await Assertions.Expect(page.Locator(ComeBack)).ToBeVisibleAsync(new() { Timeout = 15_000 });
    await MinimizeAsync(page, false);
    await page.ClickAsync(ComeBack);
    await Assertions.Expect(page.Locator(Selectors.HandCards)).ToHaveCountAsync(6);

    // Closed: opened again later, the table offers the seat the same way.
    await page.CloseAsync();
    var later = await context.NewPageAsync();
    await later.WaitForTimeoutAsync(6_000);
    await later.GotoAsync(table);
    await Assertions.Expect(later.Locator(ComeBack)).ToBeVisibleAsync(new() { Timeout = 15_000 });
    await later.ClickAsync(ComeBack);
    await Assertions.Expect(later.Locator(Selectors.HandCards)).ToHaveCountAsync(6);
  }

  /// <summary>What the browser tells a page as it is minimized or shown again; a headless browser never does by itself.</summary>
  private static Task MinimizeAsync(IPage page, bool minimized) => page.EvaluateAsync(
    """
    hidden => {
      Object.defineProperty(document, "hidden", { value: hidden, configurable: true });
      document.dispatchEvent(new Event("visibilitychange"));
    }
    """, minimized);
}
