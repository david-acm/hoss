using System.Text.RegularExpressions;

namespace Hoss.E2eTests;

/// <summary>
/// The way back to a game left by accident, in a real browser: a person at a table of bots goes to the landing
/// page, finds their game offered there, and lands back at the table with their hand.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class ResumeGameShould(HossAppFixture app)
{
  // Bot tables get random deals in E2E, so the first move can also be the card a bot partner who went Hoss asked for.
  private static readonly Regex MyTurn = new("^(YOUR BID|PICK A CARD TO PLAY|GIVE A CARD TO .+)$");

  [Fact]
  public async Task TakeThePlayerBackToTheirTableFromTheLandingPage()
  {
    var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    page.Dialog += async (_, dialog) => await dialog.AcceptAsync();   // the browser's own "leave site?" prompt
    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("Alice");
    await page.ClickAsync("[data-testid=play-bots]");
    await page.ClickAsync("[data-testid=bot-level-Easy]");
    await Assertions.Expect(page).ToHaveURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"), new() { Timeout = 15_000 });
    await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync(MyTurn, new() { Timeout = 30_000 });
    var table = new Uri(page.Url).PathAndQuery;
    var code = Regex.Match(table, @"/games/(\d+)/").Groups[1].Value;

    await page.GotoAsync("/");

    var card = page.Locator("[data-testid=resume-card]");
    await Assertions.Expect(card).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator("[data-testid=resume-code]")).ToContainTextAsync(code);
    await page.ClickAsync("[data-testid=resume-game]");

    await Assertions.Expect(page).ToHaveURLAsync(new Regex(Regex.Escape(table) + "$"));
    await Assertions.Expect(page.Locator("[data-testid=hand] [data-testid^=card-]")).ToHaveCountAsync(6);

    var seat = new Dictionary<string, string> { ["hoss-seat"] = await page.EvaluateAsync<string>("localStorage.getItem('hoss-seat')") };
    foreach (var theme in new[] { "wood", "neon" })
      await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"01d-landing-resume-{theme}", "/", p =>
        Assertions.Expect(p.Locator("[data-testid=resume-card]")).ToBeVisibleAsync(), theme, seat);
    await context.DisposeAsync();
  }
}
