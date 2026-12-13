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
      await Assertions.Expect(page.Locator("[data-testid=play-bots-Easy]")).ToBeEnabledAsync();
      await Assertions.Expect(page.Locator("[data-testid=play-bots-Medium]")).ToBeEnabledAsync();
    }, theme);

  [Fact]
  public async Task SeatThePersonWithThreeEasyBotsThatPlayUntilItIsTheirTurn()
  {
    var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("Alice");

    await page.ClickAsync("[data-testid=play-bots-Easy]");

    await Assertions.Expect(page).ToHaveURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"), new() { Timeout = 15_000 });
    await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync(MyTurn, new() { Timeout = 30_000 });
    await Assertions.Expect(page.Locator("[data-testid=hand] [data-testid^=card-]")).ToHaveCountAsync(6);
    await Assertions.Expect(page.Locator("[data-testid^=seat-badge-] [data-testid=bot-marker]")).ToHaveCountAsync(3);

    var path = new Uri(page.Url).PathAndQuery;
    await SeatBook.LearnAsync(page);
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "05-table-vs-bots", path, p =>
      Assertions.Expect(p.Locator("[data-testid=status]")).ToHaveTextAsync(MyTurn));
    await context.DisposeAsync();
  }
}
