using System.Text.RegularExpressions;

namespace Hoss.E2eTests;

/// <summary>
/// The newcomer pairing reveal at game start (issue 337) in a real browser: when a newcomer hits Ready in the lobby
/// and the game begins, the two teams appear in their team colours ("David &amp; Kit vs. Ada &amp; Vix") and each player's
/// name flies directly to its seat around the table. Returning players skip it, and reduced motion shows a still fade
/// with no sliding translation.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class PairingRevealShould(HossAppFixture app)
{
  [Fact]
  public async Task RevealPartnershipsForANewcomerAfterReadyAndSkipForReturningPlayers()
  {
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = 393, Height = 659 },
      HasTouch = true,
    });
    var page = await context.NewPageAsync();

    // Start a lobby game as David, add partner Kit and opponents Ada & Vix, then hit Ready.
    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("David");
    await page.ClickAsync("[data-testid=play-friends]");
    await page.WaitForURLAsync(new Regex(@"/games/\d+\?playerId=\d+$"));

    // Add partner bot on US and two opponent bots on THEM.
    await page.ClickAsync("[data-testid=add-bot-NorthSouth]");
    await page.ClickAsync("[data-testid=bot-level-Easy]");
    await page.ClickAsync("[data-testid=add-bot-EastWest]");
    await page.ClickAsync("[data-testid=bot-level-Easy]");
    await page.ClickAsync("[data-testid=add-bot-EastWest]");
    await page.ClickAsync("[data-testid=bot-level-Easy]");

    await page.ClickAsync("[data-testid=ready]");
    await page.WaitForURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"));

    var reveal = page.Locator("[data-testid=pairing-reveal]");
    await Assertions.Expect(reveal).ToBeVisibleAsync(new() { Timeout = 5_000 });
    await Assertions.Expect(page.Locator("[data-testid=pairing-team-us]")).ToContainTextAsync("David");
    await Assertions.Expect(page.Locator("[data-testid=pairing-vs]")).ToHaveTextAsync("vs.");
    await Assertions.Expect(page.Locator("[data-testid=pairing-chip-bottom]")).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator("[data-testid=pairing-chip-top]")).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator("[data-testid=pairing-chip-left]")).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator("[data-testid=pairing-chip-right]")).ToBeVisibleAsync();

    // Remembered in localStorage, and unmounts cleanly once the reveal finishes.
    var stored = await page.EvaluateAsync<string?>("() => localStorage.getItem('hoss-pairing-reveal')");
    stored.Should().Be("shown");
    await Assertions.Expect(reveal).ToBeHiddenAsync(new() { Timeout = 8_000 });

    // A returning player starting a second game skips the reveal.
    await page.GotoAsync("/");
    await page.ClickAsync("[data-testid=play-bots]");
    await page.ClickAsync("[data-testid=resume-ask-new]");
    await page.ClickAsync("[data-testid=bot-level-Easy]");
    await page.WaitForURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"));
    await Assertions.Expect(page.Locator("[data-testid=table]")).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator("[data-testid=pairing-reveal]")).ToHaveCountAsync(0);
  }

  [Fact]
  public async Task RespectReducedMotionWithoutFlyingChips()
  {
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = 393, Height = 659 },
      ReducedMotion = ReducedMotion.Reduce,
    });
    var page = await context.NewPageAsync();

    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("David");
    await page.ClickAsync("[data-testid=play-bots]");
    await page.ClickAsync("[data-testid=bot-level-Easy]");
    await page.WaitForURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"));

    var reveal = page.Locator("[data-testid=pairing-reveal]");
    await Assertions.Expect(reveal).ToBeVisibleAsync(new() { Timeout = 5_000 });
    await Assertions.Expect(reveal).ToHaveAttributeAsync("data-reduced-motion", "true");
    await Assertions.Expect(reveal).ToBeHiddenAsync(new() { Timeout = 8_000 });
  }
}
