using System.Text.RegularExpressions;

namespace Hoss.E2eTests;

/// <summary>
/// The one-tap game against bots in a real browser: from the landing page a person lands at a table where their
/// partner and both opponents are bots that deal and bid on their own, until it is the person's turn. The host
/// runs the bots with short delays (<see cref="HossAppFixture"/>).
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class PlayWithBotsShould(HossAppFixture app)
{
  // Bot tables get random deals in E2E, so the first move can also be the card a bot partner who went Hoss asked for.
  private static readonly Regex MyTurn = new("^(YOUR BID|PICK A CARD TO PLAY|GIVE A CARD TO .+)$");

  [Theory]
  [InlineData("wood", "01b-landing-bots-wood")]
  [InlineData("neon", "01c-landing-bots-neon")]
  public Task OfferBotsOnTheLandingPageWithoutScrolling(string theme, string step) =>
    Screens.CaptureAsync(app.Browser, app.BaseUrl, step, "/", async page =>
    {
      await page.Locator("input[placeholder='Your name']").FillAsync("Alice");
      await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeEnabledAsync();
    }, theme);

  [Theory]
  [InlineData("wood", "01d-bots-level-wood")]
  [InlineData("neon", "01e-bots-level-neon")]
  public Task AskTheLevelInASheetWithoutScrolling(string theme, string step) =>
    Screens.CaptureAsync(app.Browser, app.BaseUrl, step, "/", async page =>
    {
      await page.Locator("input[placeholder='Your name']").FillAsync("Alice");
      await page.ClickAsync("[data-testid=play-bots]");
      await Assertions.Expect(page.Locator("[data-testid=bot-level-Medium]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=bot-level-Easy]")).ToBeInViewportAsync(new() { Ratio = 1 });
    }, theme);

  [Fact]
  public async Task SeatThePersonWithThreeEasyBotsThatPlayUntilItIsTheirTurn()
  {
    var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("Alice");

    await page.ClickAsync("[data-testid=play-bots]");
    await page.ClickAsync("[data-testid=bot-level-Easy]");

    await Assertions.Expect(page).ToHaveURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"), new() { Timeout = 15_000 });
    await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync(MyTurn, new() { Timeout = 30_000 });
    await Assertions.Expect(page.Locator(Selectors.HandCards)).ToHaveCountAsync(6);
    await Assertions.Expect(page.Locator("[data-testid^=seat-badge-] [data-testid=bot-marker]")).ToHaveCountAsync(3);

    var path = new Uri(page.Url).PathAndQuery;
    await SeatBook.LearnAsync(page);
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "05-table-vs-bots", path, p =>
      Assertions.Expect(p.Locator("[data-testid=status]")).ToHaveTextAsync(MyTurn));
    await context.DisposeAsync();
  }

  /// <summary>
  /// Two people and two bots in the lobby: one changes a bot's level, the other sees it at once, and is taken to the table
  /// although they are looking at the level sheet when the game starts.
  /// </summary>
  [Fact]
  public async Task ChangeABotsLevelInTheLobbyInFrontOfAFriend()
  {
    await using var annsBrowser = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    await using var bobsBrowser = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var ann = await annsBrowser.NewPageAsync();
    var bob = await bobsBrowser.NewPageAsync();
    await ann.GotoAsync("/");
    await ann.Locator("input[placeholder='Your name']").FillAsync("Ann");
    await ann.ClickAsync("[data-testid=play-friends]");
    await ann.WaitForURLAsync(new Regex(@"/games/\d+\?playerId=\d+$"));
    foreach (var team in new[] { "NorthSouth", "EastWest" })
    {
      await ann.ClickAsync($"[data-testid=add-bot-{team}]");
      await ann.ClickAsync("[data-testid=bot-level-Easy]");
    }

    await bob.GotoAsync(new Uri(ann.Url).AbsolutePath);
    await bob.Locator("input[placeholder='Your name']").FillAsync("Bob");
    await bob.ClickAsync("[data-testid=join-EastWest]");
    await Assertions.Expect(bob.Locator("[data-testid=change-level-1]")).ToHaveTextAsync(new Regex("EASY"));

    await ann.ClickAsync("[data-testid=change-level-1]");
    await ann.ClickAsync("[data-testid=bot-level-Medium]");

    await Assertions.Expect(ann.Locator("[data-testid=change-level-1]")).ToHaveTextAsync(new Regex("MEDIUM"));
    await Assertions.Expect(bob.Locator("[data-testid=change-level-1]")).ToHaveTextAsync(new Regex("MEDIUM"));
    await Assertions.Expect(bob.Locator("[data-testid=change-level-2]")).ToHaveTextAsync(new Regex("EASY"));

    await bob.ClickAsync("[data-testid=ready]");
    await bob.ClickAsync("[data-testid=change-level-2]");
    await Assertions.Expect(bob.Locator("[data-testid=bot-level-sheet]")).ToBeVisibleAsync();
    await ann.ClickAsync("[data-testid=ready]");

    await ann.WaitForURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"));
    await bob.WaitForURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"));
  }

  [Fact]
  public async Task RevealPartnershipsForEverySeatedPlayerAfterReady()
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

    // Nothing is remembered in localStorage, and the reveal unmounts cleanly once it finishes.
    var stored = await page.EvaluateAsync<string?>("() => localStorage.getItem('hoss-pairing-reveal')");
    stored.Should().BeNull();
    await Assertions.Expect(reveal).ToBeHiddenAsync(new() { Timeout = 8_000 });

    // A returning player starting a second game sees the pairing reveal again.
    await page.GotoAsync("/");
    await page.ClickAsync("[data-testid=play-bots]");
    await page.ClickAsync("[data-testid=resume-ask-new]");
    await page.ClickAsync("[data-testid=bot-level-Easy]");
    await page.WaitForURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"));
    await Assertions.Expect(page.Locator("[data-testid=table]")).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator("[data-testid=pairing-reveal]")).ToBeVisibleAsync(new() { Timeout = 5_000 });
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

  [Fact]
  public async Task DealTheCardsOnlyAfterThePairingRevealIsOver()
  {
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = 393, Height = 659 },
      HasTouch = true,
    });
    var page = await context.NewPageAsync();

    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("David");
    await page.ClickAsync("[data-testid=play-bots]");
    await page.ClickAsync("[data-testid=bot-level-Easy]");
    await page.WaitForURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"));

    var reveal = page.Locator("[data-testid=pairing-reveal]");
    await Assertions.Expect(reveal).ToBeVisibleAsync(new() { Timeout = 5_000 });
    var cards = page.Locator("[data-testid=hand] .playing-card, [data-testid^=card-backs-] .playing-card");

    // The bot dealer deals while the reveal is up: no card shows until the reveal is over.
    await page.WaitForTimeoutAsync(1_200);
    await Assertions.Expect(reveal).ToBeVisibleAsync();
    await Assertions.Expect(cards).ToHaveCountAsync(0);

    await Assertions.Expect(reveal).ToBeHiddenAsync(new() { Timeout = 8_000 });
    await Assertions.Expect(page.Locator("[data-testid=hand] .playing-card")).ToHaveCountAsync(6, new() { Timeout = 8_000 });
    await Assertions.Expect(page.Locator("[data-testid=hand] [data-motion=dealt]")).ToHaveCountAsync(6);

    // Returning player: the reveal plays again, and the deal follows it.
    await page.GotoAsync("/");
    await page.ClickAsync("[data-testid=play-bots]");
    await page.ClickAsync("[data-testid=resume-ask-new]");
    await page.ClickAsync("[data-testid=bot-level-Easy]");
    await page.WaitForURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"));
    await Assertions.Expect(page.Locator("[data-testid=table]")).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator("[data-testid=pairing-reveal]")).ToBeVisibleAsync(new() { Timeout = 5_000 });
    await Assertions.Expect(page.Locator("[data-testid=pairing-reveal]")).ToBeHiddenAsync(new() { Timeout = 8_000 });
    await Assertions.Expect(page.Locator("[data-testid=hand] .playing-card")).ToHaveCountAsync(6, new() { Timeout = 8_000 });
  }
}
