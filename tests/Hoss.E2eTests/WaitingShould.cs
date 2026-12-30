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

  /// <summary>The iPhone app's screens: the bands the phone keeps for itself leave the card less room than a browser's page.</summary>
  private static readonly (string Name, int Width, int Height, Screens.SafeArea Area)[] App =
  [
    ("app-iphone-15", 393, 852, Screens.SafeArea.DynamicIsland),
    ("app-iphone-mini", 375, 812, new(50, 34)),
    ("app-iphone-se", 375, 667, new(20, 0)),
  ];

  /// <summary>The ways in the card lies over: it must lie over none of them.</summary>
  private const string Covered = """
    () => ['name-block', 'play-friends', 'play-bots', 'code-join'].filter(id => {
      const e = document.querySelector(`[data-testid=${id}]`), r = e.getBoundingClientRect(), c = document.querySelector('.connection-banner').getBoundingClientRect();
      return r.bottom > c.top + 1 && r.top < c.bottom - 1 && r.right > c.left + 1 && r.left < c.right - 1;
    })
    """;

  [Theory]
  [InlineData("wood", "en-US", "We're setting up the table...")]
  [InlineData("neon", "en-US", "We're setting up the table...")]
  [InlineData("wood", "es-MX", "Estamos poniendo la mesa...")]
  public async Task TellTheWaitOnTheLandingPageAndCoverNoWayIn(string theme, string locale, string first)
  {
    using var flags = app.WithFlags(HossFeatures.WaitingMessages, HossFeatures.TipJar, HossFeatures.Spanish);
    System.IO.Directory.CreateDirectory(Screens.Directory);
    var pages = Screens.Viewports.Concat(Screens.Phones).Where(v => v.Name is not ("large" or "iphone-safari"));   // both roomier than one that stays
    var sizes = App.Concat(pages.Select(v => (v.Name, v.Width, v.Height, new Screens.SafeArea(0, 0))));

    string[][] problems;
    using (app.WithTheServerAsleep())   // one sleep for them all, side by side: each waits a few seconds for its card
      problems = await Task.WhenAll(sizes.Select(CoveredAtAsync));

    string.Join("; ", problems.SelectMany(p => p)).Should().BeEmpty();

    async Task<string[]> CoveredAtAsync((string Name, int Width, int Height, Screens.SafeArea Area) size)
    {
      await using var context = await app.Browser.NewContextAsync(new()
      {
        BaseURL = app.BaseUrl,
        Locale = locale,
        ViewportSize = new() { Width = size.Width, Height = size.Height },
        HasTouch = size.Width < 1000,
      });
      await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
      await context.AddInitScriptAsync(size.Area.Script);
      var page = await context.NewPageAsync();
      await page.GotoAsync("/");
      await Assertions.Expect(page.Locator("[data-testid=waiting-line]")).ToHaveTextAsync(first, new() { Timeout = 30_000 });
      await Assertions.Expect(page.Locator("[data-testid=waiting-support-line]")).ToBeAttachedAsync();
      await page.Locator(".connection-banner").EvaluateAsync("e => Promise.all(e.getAnimations().map(a => a.finished))");   // at rest, not on its way in
      var covered = await page.EvaluateAsync<string[]>(Covered);
      await page.ScreenshotAsync(new() { Path = Path.Join(Screens.Directory, $"waiting-{theme}-{locale}-{size.Name}.png"), Animations = ScreenshotAnimations.Disabled });
      return [.. covered.Select(id => $"{size.Name} {size.Width}x{size.Height}: the card lies over {id}")];
    }
  }

  /// <summary>With the flag off the page keeps the small pill it had, where it was: it takes no taps and shows no card.</summary>
  [Fact]
  public async Task KeepTheSmallPillWithTheFlagOff()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = 1280, Height = 800 } });
    var page = await context.NewPageAsync();
    using (app.WithTheServerAsleep())
    {
      await page.GotoAsync("/");
      await Assertions.Expect(page.Locator("[data-testid=connection-status]")).ToHaveTextAsync("Trying to connect...", new() { Timeout = 15_000 });
      await Assertions.Expect(page.Locator(Card)).ToHaveCountAsync(0);
      await page.Locator(".connection-banner").EvaluateAsync("e => Promise.all(e.getAnimations().map(a => a.finished))");
      var pill = await page.Locator(".connection-banner").BoundingBoxAsync();
      (pill!.X + pill.Width / 2).Should().BeApproximately(640, 2, "the pill is centred, as before");
      pill.Height.Should().BeLessThan(60);
    }
  }

  /// <summary>Every scene stands still for a player who asked for less motion: read in the reconnect card, which carries them all.</summary>
  [Fact]
  public async Task StandStillWithReducedMotion()
  {
    using var flags = app.WithFlags(HossFeatures.WaitingMessages);
    (await MovingAsync(ReducedMotion.NoPreference)).Should().NotBeEmpty("the scenes move for everyone else");
    (await MovingAsync(ReducedMotion.Reduce)).Should().BeEmpty();
  }

  /// <summary>What moves on the reconnect card with all its scenes shown at once.</summary>
  private async Task<string[]> MovingAsync(ReducedMotion motion)
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ReducedMotion = motion });
    var page = await OpenPageAsync(context);   // with its theme, whose pace the scenes take
    return await page.EvaluateAsync<string[]>("""
      async () => {
        const modal = document.getElementById('components-reconnect-modal');
        modal.classList.add('components-reconnect-show');
        modal.dataset.waiting = '';
        modal.showModal();
        modal.querySelectorAll('[data-waiting-line]').forEach(l => { l.hidden = false; });
        for (let i = 0; i < 2; i++) await new Promise(requestAnimationFrame);   // the animations start with the frame
        return document.getAnimations().filter(a => modal.contains(a.effect.target)).map(a => `${a.effect.target.className}: ${a.animationName}`);
      }
      """);
  }

  /// <summary>Feedback opened during the wait: its dialog is on top, so CANCEL and SEND can be seen and tapped.</summary>
  [Fact]
  public async Task LieUnderTheFeedbackDialog()
  {
    using var flags = app.WithFlags(HossFeatures.WaitingMessages, HossFeatures.TipJar);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = 360, Height = 640 }, HasTouch = true });
    var page = await context.NewPageAsync();
    using (app.WithTheServerAsleep())
    {
      await page.GotoAsync("/");
      await Assertions.Expect(page.Locator("[data-testid=waiting-support]")).ToBeVisibleAsync(new() { Timeout = 15_000 });
      await page.ClickAsync("[data-testid=feedback-button]");
      await page.Locator("[data-testid=feedback-dialog]").WaitForAsync();

      (await page.EvaluateAsync<bool>("""
        () => {
          const r = document.querySelector('[data-testid=waiting-support]').getBoundingClientRect();
          return document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2).closest('.connection-banner') === null;
        }
        """)).Should().BeTrue("the dialog and its scrim are over the card");
    }
  }

  [Fact]
  public async Task KeepClearOfTheHandAtTheTable()
  {
    using var flags = app.WithFlags(HossFeatures.WaitingMessages);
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
    using var flags = app.WithFlags(HossFeatures.WaitingMessages, HossFeatures.TipJar);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true });
    var page = await OpenPageAsync(context);
    var awake = new TaskCompletionSource();
    await page.RouteAsync(Negotiate, async route =>
    {
      await awake.Task;
      await route.ContinueAsync();
    });

    await page.EvaluateAsync(Drop);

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

  /// <summary>A computer waking up: the first try fails before its Wi-Fi is back, and the second is the one the server holds.</summary>
  [Fact]
  public async Task TellTheWaitWhenALaterTryIsTheOneHeld()
  {
    using var flags = app.WithFlags(HossFeatures.WaitingMessages);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenPageAsync(context);
    var awake = new TaskCompletionSource();
    var tries = 0;
    await page.RouteAsync(Negotiate, async route =>
    {
      if (Interlocked.Increment(ref tries) == 1)
      {
        await route.AbortAsync();
        return;
      }
      await awake.Task;
      await route.ContinueAsync();
    });

    await page.EvaluateAsync(Drop);

    await Assertions.Expect(page.Locator("[data-waiting-line]:visible")).ToContainTextAsync("We're setting up the table...", new() { Timeout = 20_000 });
    awake.SetResult();
    await Assertions.Expect(page.Locator("#components-reconnect-modal")).Not.ToBeVisibleAsync(new() { Timeout = 30_000 });
  }

  /// <summary>The lines are decoration: without their script the card still opens, and the page still comes back.</summary>
  [Fact]
  public async Task ReconnectWithoutTheLinesScript()
  {
    using var flags = app.WithFlags(HossFeatures.WaitingMessages);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    await context.RouteAsync("**/hoss-waiting*.js", route => route.AbortAsync());
    var page = await OpenPageAsync(context);
    var awake = new TaskCompletionSource();
    await page.RouteAsync(Negotiate, async route =>
    {
      await awake.Task;
      await route.ContinueAsync();
    });

    await page.EvaluateAsync(Drop);

    await Assertions.Expect(page.Locator("[data-testid=reconnecting]")).ToBeVisibleAsync(new() { Timeout = 10_000 });
    awake.SetResult();
    await Assertions.Expect(page.Locator("#components-reconnect-modal")).Not.ToBeVisibleAsync(new() { Timeout = 30_000 });
  }

  private const string Negotiate = "**/_blazor/negotiate**";

  /// <summary>Ends the page's connections, as a server that stops does.</summary>
  private const string Drop = "() => window.__hossSockets.forEach(s => s.close())";

  /// <summary>The landing page, connected, with its sockets kept for <see cref="Drop"/>.</summary>
  private static async Task<IPage> OpenPageAsync(IBrowserContext context)
  {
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
    return page;
  }
}
