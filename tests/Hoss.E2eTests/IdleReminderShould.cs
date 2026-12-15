namespace Hoss.E2eTests;

/// <summary>
/// The idle reminder's clock (wwwroot/hoss-reminder.js) in a real browser, on Playwright's fake clock: reminders 15, 30
/// and 60 s into your move's wait, never more than three, a tap starting the wait over, and nothing while the page is
/// hidden. The page side (what a reminder does to the table) is the bUnit IdleReminderShould's.
/// The module runs on a bare page of the app's origin, not on a Blazor page: Playwright's clock fakes every timer of the
/// page, SignalR's too, so minutes of fake time would time the circuit's connection out in an instant (no real answer
/// can arrive inside a jump), Blazor would show #blazor-error-ui and ErrorCard would reload the page under the test
/// (#212). A player's real clock never runs ahead of the network like that. The real module is served by the app.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class IdleReminderShould(HossAppFixture app)
{
  // A page of the app's origin with no Blazor on it, so no circuit runs on the fake clock.
  private const string BarePage = "/idle-reminder-under-test";

  // A stand-in for the .NET page: it records each reminder's number.
  private const string Start = """
    async () => {
      window.__nudges = [];
      window.__reminder = await import('/_content/Hoss.Ui/hoss-reminder.js');
      __reminder.remind({ invokeMethodAsync: (name, n) => { window.__nudges.push(name + ':' + n); return Promise.resolve(); } }, [15000, 30000, 60000]);
    }
    """;

  private async Task<IPage> OpenAsync(IBrowserContext context)
  {
    var page = await context.NewPageAsync();
    await page.RouteAsync($"**{BarePage}", route => route.FulfillAsync(new()
    {
      ContentType = "text/html",
      Body = "<!DOCTYPE html><html><head><title>Idle reminder</title></head><body></body></html>",
    }));
    await page.Clock.InstallAsync();
    await page.GotoAsync(BarePage);
    await page.EvaluateAsync(Start);
    (await page.EvaluateAsync<bool>("() => window.Blazor === undefined")).Should().BeTrue("no circuit may run on the fake clock");
    return page;
  }

  private static Task<string[]> NudgesAsync(IPage page) => page.EvaluateAsync<string[]>("() => window.__nudges");

  [Fact]
  public async Task RemindAtFifteenThirtyAndSixtySecondsThenStop()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);

    await page.Clock.RunForAsync(14_000);
    (await NudgesAsync(page)).Should().BeEmpty();
    await page.Clock.RunForAsync(1_000);
    (await NudgesAsync(page)).Should().Equal("Nudged:1");
    await page.Clock.RunForAsync(15_000);
    (await NudgesAsync(page)).Should().Equal("Nudged:1", "Nudged:2");
    await page.Clock.RunForAsync(30_000);
    (await NudgesAsync(page)).Should().Equal("Nudged:1", "Nudged:2", "Nudged:3");
    await page.Clock.RunForAsync(600_000);

    (await NudgesAsync(page)).Should().HaveCount(3, "a move gets at most three");
  }

  [Fact]
  public async Task StartTheWaitOverOnATap()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);

    await page.Clock.RunForAsync(10_000);
    await page.Mouse.ClickAsync(2, 2);
    await page.Clock.RunForAsync(14_000);
    (await NudgesAsync(page)).Should().BeEmpty("the player tapped 14 s ago");
    await page.Clock.RunForAsync(1_000);

    (await NudgesAsync(page)).Should().Equal("Nudged:1");
  }

  [Fact]
  public async Task NeverTickWhileThePageIsHidden()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);
    const string Hide = "hidden => { Object.defineProperty(document, 'hidden', { configurable: true, get: () => hidden }); document.dispatchEvent(new Event('visibilitychange')); }";

    await page.Clock.RunForAsync(10_000);
    await page.EvaluateAsync(Hide, true);
    await page.Clock.RunForAsync(120_000);
    (await NudgesAsync(page)).Should().BeEmpty();
    await page.EvaluateAsync(Hide, false);
    await page.Clock.RunForAsync(15_000);

    (await NudgesAsync(page)).Should().ContainSingle().Which.Should().Be("Nudged:1", "showing the page again starts the wait over");
  }

  [Fact]
  public async Task StopWhenTheMoveIsMade()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);

    await page.EvaluateAsync("() => __reminder.stop()");
    await page.Clock.RunForAsync(120_000);

    (await NudgesAsync(page)).Should().BeEmpty();
  }
}
