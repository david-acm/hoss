using System.Diagnostics;
using System.Text.Json;
using Hoss.Features.GetFeatures;

namespace Hoss.E2eTests;

/// <summary>Temporary (never merged): records the first game from the first screen into a real table, at a new reader's pace.</summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "TutorialReview")]
public sealed class TutorialReviewVideo(HossAppFixture app)
{
  private const string Read = """
    () => {
      const vis = e => { const r = e.getBoundingClientRect(), s = getComputedStyle(e); return r.width > 0 && r.height > 0 && s.visibility !== 'hidden' && +s.opacity > .05; };
      const tap = [...document.querySelectorAll('button[data-coach=focus]:not([disabled]), [data-testid=timeline-next]:not([disabled]), [data-testid=timeline-done]:not([disabled]), [data-testid=learn-name-done]')].filter(vis);
      const words = document.querySelector('[data-testid=learn-end]') ?? document.querySelector('[data-testid=learn-score]') ?? document.querySelector('[data-testid=timeline-words]') ?? document.querySelector('[data-words]');
      return JSON.stringify({
        url: location.pathname + location.search,
        step: document.querySelector('[data-testid=learn]')?.dataset.step ?? null,
        frame: document.querySelector('[data-testid=game-timeline]')?.dataset.frame ?? null,
        words: (words?.innerText ?? '').replace(/\s+/g, ' ').trim(),
        all: document.body.innerText.replace(/\s+/g, ' ').trim().slice(0, 1500),
        taps: tap.map(t => (t.getAttribute('aria-label') || t.innerText).trim()),
        small: [...document.querySelectorAll('body *')].filter(e => vis(e) && [...e.childNodes].some(n => n.nodeType === 3 && n.data.trim())).map(e => [parseFloat(getComputedStyle(e).fontSize), e.textContent.trim().slice(0, 40)]).filter(f => f[0] < 13).slice(0, 12),
      });
    }
    """;

  [Theory]
  [InlineData("table", 390, 844, 4000)]
  [InlineData("table-hint", 390, 844, 4000)]
  public async Task Record(string name, int width, int height, int wordsPerMinute)
  {
    if (Environment.GetEnvironmentVariable("REVIEW_NAME") is { } only && only != name)
      return;
    using var flags = name == "table" ? app.WithFlags(HossFeatures.TapAndSee, HossFeatures.TrickHint) : app.WithFlags(HossFeatures.TapAndSee, HossFeatures.TrickHint, HossFeatures.BidHint);
    var folder = Path.Join(Screens.Directory, "..", "review", name);
    Directory.CreateDirectory(folder);
    var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = width, Height = height },
      HasTouch = true,
      Locale = name == "es" ? "es" : null,
      RecordVideoDir = folder,
      RecordVideoSize = new() { Width = width, Height = height },
    });
    await SmokeDevice.HoldAsync(context);
    await context.AddInitScriptAsync("localStorage.setItem('hoss-name', 'Sam');");
    var log = new List<object>();
    var clock = Stopwatch.StartNew();
    var page = await context.NewPageAsync();
    try
    {
      await page.GotoAsync("/learn?hand=4");
      var last = "";
      var shot = 0;
      for (var i = 0; i < 160 && clock.Elapsed < TimeSpan.FromMinutes(12); i++)
      {
        if (page.Url.Contains("/games/"))
          break;
        await page.Locator("button[data-coach=focus]:not([disabled]), [data-testid=timeline-next]:not([disabled]), [data-testid=timeline-done]:not([disabled]), [data-testid=learn-name-field], [data-testid=bid-cards], [data-testid=bidding]").First.WaitForAsync(new() { Timeout = 60_000 });
        var ready = clock.Elapsed.TotalSeconds;
        await page.WaitForTimeoutAsync(700);
        var at = await page.EvaluateAsync<string>(Read);
        using var read = JsonDocument.Parse(at);
        var words = read.RootElement.GetProperty("words").GetString()!;
        if (read.RootElement.GetProperty("url").GetString()!.Contains("/games/"))
          break;
        var naming = await page.Locator("[data-testid=learn-name-field]").IsVisibleAsync();
        var pause = words == last ? 500 : 900 + words.Split(' ').Length * 60_000 / wordsPerMinute;
        last = words;
        await page.WaitForTimeoutAsync(Math.Min(pause, 14_000));
        await page.ScreenshotAsync(new() { Path = Path.Join(folder, $"{++shot:000}.png") });
        log.Add(new { shot, ready, tapped = clock.Elapsed.TotalSeconds, at = read.RootElement.Clone() });
        if ( !naming && i < 40)
        {
          // What a finger on another card says.
          var other = page.Locator($"{Selectors.HandCards}:not([data-coach=focus])").Last;
          if (await other.CountAsync() > 0 && await other.IsVisibleAsync() && await other.BoundingBoxAsync() is { } box)
          {
            await page.Mouse.ClickAsync(box.X + box.Width / 2, box.Y + box.Height / 2);
            await page.WaitForTimeoutAsync(500);
            await page.ScreenshotAsync(new() { Path = Path.Join(folder, $"{shot:000}-wrong.png") });
          }
        }
        if (naming)
        {
          await page.Locator("[data-testid=learn-name-field]").FillAsync("Sam");
          await page.WaitForTimeoutAsync(1200);
          await page.Locator("[data-testid=learn-name-done]").ClickAsync();
        }
        else
        {
          var next = page.Locator("[data-testid=timeline-next]:not([disabled])");
          var done = page.Locator("[data-testid=timeline-done]:not([disabled])");
          var target = await next.IsVisibleAsync() ? next : await done.IsVisibleAsync() ? done : page.Locator("button[data-coach=focus]:not([disabled])").First;
          await target.ClickAsync(new() { Timeout = 15_000 });
        }
        await page.WaitForTimeoutAsync(naming || i < 3 ? 350 : 900);
        if (await page.Locator("[data-testid=hand-title]").IsVisibleAsync())
          await page.ScreenshotAsync(new() { Path = Path.Join(folder, $"{++shot:000}-title.png") });
        if (words.Contains("PLAY A REAL", StringComparison.OrdinalIgnoreCase) || await page.Locator("[data-testid=play-a-real-one]").CountAsync() == 0 && words == "")
          await page.WaitForTimeoutAsync(1500);
      }

      // The real table after the last button: what a new player meets. Bids PASS and plays the first card it may.
      for (var i = 0; i < 110; i++)
      {
        await page.WaitForTimeoutAsync(1300);
        await page.ScreenshotAsync(new() { Path = Path.Join(folder, $"{++shot:000}-real.png") });
        log.Add(new { shot, at = JsonDocument.Parse(await page.EvaluateAsync<string>(Read)).RootElement.Clone(), t = clock.Elapsed.TotalSeconds });
        if (i % 2 == 0)
          continue;
        foreach (var way in new[] { "[data-testid=trump-choice] ~ * .main:not([disabled]), .actions .main:not([disabled]), button.main:not([disabled])", "[data-testid=trump-choice] button.suit:not([disabled])", name == "table" ? "[data-testid=bid-Pass]:not([disabled])" : "[data-testid=bid-pad] button:not([disabled]):not([data-testid=bid-Pass])", "[data-testid=bid-pad] button:not([disabled])", "[data-testid=bid-Pass]:not([disabled])", ".actions .main:not([disabled])", $"{Selectors.HandCards}:not([disabled]):not([aria-disabled])" })
        {
          var control = page.Locator(way).First;
          if (await control.IsVisibleAsync())
          {
            try { await control.ClickAsync(new() { Timeout = 2_000 }); } catch (Exception e) when (e is PlaywrightException or TimeoutException) { }
            break;
          }
        }
      }
    }
    catch (Exception e) when (e is PlaywrightException or TimeoutException)
    {
      log.Add(new { failed = e.Message, t = clock.Elapsed.TotalSeconds });
      await page.ScreenshotAsync(new() { Path = Path.Join(folder, "failed.png") });
    }
    finally
    {
      await context.CloseAsync();
      await File.WriteAllTextAsync(Path.Join(folder, "log.json"), JsonSerializer.Serialize(log, new JsonSerializerOptions { WriteIndented = true }));
    }
  }
}
