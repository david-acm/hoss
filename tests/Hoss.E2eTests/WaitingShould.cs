using Hoss.Features.GetFeatures;

namespace Hoss.E2eTests;

/// <summary>
/// What a player sees while the server wakes (docs/waiting.md) in a real browser: the waiting
/// card with its scene over the landing page, covering none of the ways in, in both themes and languages; the short one at
/// the table, clear of the hand; and, on a page already open, the lines on the website's reconnect card.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class WaitingShould(HossAppFixture app)
{
  private const string Card = "[data-testid=waiting-card]";

  /// <summary>The middle of each way in is still the way in's own: the card lies over none of them.</summary>
  private const string Covered = """
    () => ['name-block', 'play-friends', 'play-bots'].filter(id => {
      const e = document.querySelector(`[data-testid=${id}]`), r = e.getBoundingClientRect(), c = document.querySelector('.connection-banner').getBoundingClientRect();
      return r.bottom > c.top + 1 && r.top < c.bottom - 1;
    })
    """;

  [Theory]
  [InlineData("wood", "en-US", "We're setting up the table...")]
  [InlineData("neon", "en-US", "We're setting up the table...")]
  [InlineData("wood", "es-MX", "Estamos poniendo la mesa...")]
  public async Task TellTheWaitOnTheLandingPageAndCoverNoWayIn(string theme, string locale, string first)
  {
    using var flags = app.WithFlags(HossFeatures.TipJar, HossFeatures.Spanish);
    var problems = new List<string>();
    foreach (var (name, width, height) in Screens.Viewports.Concat(Screens.Phones).Where(v => v.Name is not ("large" or "iphone-safari")))   // both roomier than one that stays
    {
      await using var context = await app.Browser.NewContextAsync(new()
      {
        BaseURL = app.BaseUrl,
        Locale = locale,
        ViewportSize = new() { Width = width, Height = height },
        HasTouch = width < 1000,
      });
      await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
      var page = await context.NewPageAsync();
      using (app.WithTheServerAsleep())
      {
        await page.GotoAsync("/");
        await Assertions.Expect(page.Locator("[data-testid=waiting-line]")).ToHaveTextAsync(first, new() { Timeout = 15_000 });
        problems.AddRange((await page.EvaluateAsync<string[]>(Covered)).Select(id => $"{name} {width}x{height}: the card lies over {id}"));
        System.IO.Directory.CreateDirectory(Screens.Directory);
        await page.ScreenshotAsync(new() { Path = Path.Join(Screens.Directory, $"waiting-{theme}-{locale}-{name}.png"), Animations = ScreenshotAnimations.Disabled });
      }
      await Assertions.Expect(page.Locator(Card)).ToHaveCountAsync(0, new() { Timeout = 15_000 });
    }

    problems.Should().BeEmpty();
  }

  [Fact]
  public async Task KeepClearOfTheHandAtTheTable()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("Alice");
    await page.ClickAsync("[data-testid=play-bots]");
    await page.ClickAsync("[data-testid=bot-level-Easy]");
    await page.Locator("[data-testid=bid-pad] button:not(:disabled)").First.WaitForAsync(new() { Timeout = 30_000 });

    using (app.WithTheServerAsleep())
    {
      await page.Locator("[data-testid=bid-pad] button:not(:disabled)").First.ClickAsync();
      await Assertions.Expect(page.Locator(Card)).ToBeVisibleAsync(new() { Timeout = 15_000 });
      var (card, hand) = (await page.Locator(".connection-banner").BoundingBoxAsync(), await page.Locator("[data-testid=hand]").BoundingBoxAsync());
      (card!.Y + card.Height).Should().BeLessThan(hand!.Y);
      await Assertions.Expect(page.Locator("[data-testid=waiting-support]")).ToHaveCountAsync(0);
      await page.ScreenshotAsync(new() { Path = Path.Join(Screens.Directory, "waiting-table.png"), Animations = ScreenshotAnimations.Disabled });
    }
    await Assertions.Expect(page.Locator(Card)).ToHaveCountAsync(0, new() { Timeout = 15_000 });
  }

  /// <summary>
  /// The server went to sleep under an open page: its connection ends, and Blazor's first try to get it back is held for as
  /// long as the server takes to wake.
  /// </summary>
  [Fact]
  public async Task TellTheWaitOnAPageWhoseServerWentToSleep()
  {
    using var flags = app.WithFlags(HossFeatures.TipJar);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true });
    await context.AddInitScriptAsync("""
      (() => {
        const Native = window.WebSocket;
        window.__hossSockets = [];
        window.WebSocket = function (...args) { const s = new Native(...args); window.__hossSockets.push(s); return s; };
        window.WebSocket.prototype = Native.prototype;
        Object.assign(window.WebSocket, { CONNECTING: 0, OPEN: 1, CLOSING: 2, CLOSED: 3 });
      })();
      """);
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator("[data-testid=play-bots]").WaitForAsync();
    await page.WaitForFunctionAsync("() => window.__hossSockets.some(s => s.readyState === 1)");
    var awake = new TaskCompletionSource();
    await page.RouteAsync("**/_blazor/negotiate**", async route =>
    {
      await awake.Task;
      await route.ContinueAsync();
    });

    await page.EvaluateAsync("() => window.__hossSockets.forEach(s => s.close())");

    var line = page.Locator("[data-waiting-line]:visible");
    await Assertions.Expect(page.Locator("[data-testid=reconnecting]")).ToBeVisibleAsync(new() { Timeout = 10_000 });
    await Assertions.Expect(line).ToContainTextAsync("We're setting up the table...", new() { Timeout = 10_000 });
    await Assertions.Expect(page.Locator("[data-testid=reconnect-support]")).ToBeVisibleAsync();
    await page.ScreenshotAsync(new() { Path = Path.Join(Screens.Directory, "waiting-reconnect.png"), Animations = ScreenshotAnimations.Disabled });
    await Assertions.Expect(line).ToContainTextAsync("Shuffling the cards...", new() { Timeout = 10_000 });

    awake.SetResult();
    await Assertions.Expect(page.Locator("#components-reconnect-modal")).Not.ToBeVisibleAsync(new() { Timeout = 30_000 });
    await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeVisibleAsync();
  }
}
