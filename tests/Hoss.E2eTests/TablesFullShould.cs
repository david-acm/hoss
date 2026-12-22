using System.Text.RegularExpressions;
using Hoss.Features.GetFeatures;

namespace Hoss.E2eTests;

/// <summary>
/// The landing page of the real host while its tables are full (docs/table-limits.md): PLAY WITH FRIENDS, PLAY WITH BOTS and
/// LEARN TO PLAY each show the friendly card, in both themes and languages at the three supported sizes with nothing
/// scrolling, and TRY AGAIN opens the table once there is room.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class TablesFullShould(HossAppFixture app)
{
  private static readonly string[] Ways = ["friends", "bots", "learn"];

  [Theory]
  [InlineData("wood", "en", "All tables are full")]
  [InlineData("neon", "en", "All tables are full")]
  [InlineData("wood", "es", "Todas las mesas están llenas")]
  [InlineData("neon", "es", "Todas las mesas están llenas")]
  public async Task SaySoOverTheLandingPageForEveryWayToStart(string theme, string language, string title)
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);
    using var learn = app.WithFeature(HossFeatures.LearnMode);
    using var api = app.Api();
    await NewGame.CreateAsync(api);   // a table in play, so the limits below are reached
    using var full = app.WithTableLimits(bots: 1, friends: 1);

    foreach (var way in Ways)
      await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"tables-full-{way}-{language}-{theme}", "/", async page =>
      {
        await page.Locator("input#name").FillAsync("Alice");
        await StartAsync(page, way);
        await Assertions.Expect(page.Locator("[data-testid=tables-full-title]")).ToHaveTextAsync(title);
        await Assertions.Expect(page.Locator("[data-testid=tables-full]")).ToBeInViewportAsync(new() { Ratio = 1 });
        foreach (var button in new[] { "tables-full-ok", "tables-full-retry" })
        {
          await Assertions.Expect(page.Locator($"[data-testid={button}]")).ToBeEnabledAsync();
          await SpanishShould.AssertOneLineAsync(page, $"[data-testid={button}]");
        }
      }, Screens.Viewports, theme, new Dictionary<string, string> { ["hoss-settings"] = $$"""{"language":"{{language}}"}""" }, touch: false);
  }

  [Theory]
  [InlineData("wood", "en", "Bot tables are full")]
  [InlineData("neon", "en", "Bot tables are full")]
  [InlineData("wood", "es", "Las mesas con bots están llenas")]
  [InlineData("neon", "es", "Las mesas con bots están llenas")]
  public async Task PointToFriendsWhileOnlyBotTablesAreFull(string theme, string language, string title)
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);
    using var learn = app.WithFeature(HossFeatures.LearnMode);
    using var api = app.Api();
    await NewGame.CreateAsync(api);
    using var full = app.WithTableLimits(bots: 1, friends: 1000);

    foreach (var way in new[] { "bots", "learn" })
      await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"bot-tables-full-{way}-{language}-{theme}", "/", async page =>
      {
        await page.Locator("input#name").FillAsync("Alice");
        await StartAsync(page, way);
        await Assertions.Expect(page.Locator("[data-testid=tables-full-title]")).ToHaveTextAsync(title);
        await Assertions.Expect(page.Locator("[data-testid=tables-full]")).ToBeInViewportAsync(new() { Ratio = 1 });
        foreach (var button in new[] { "tables-full-friends", "tables-full-ok", "tables-full-retry" })
        {
          await Assertions.Expect(page.Locator($"[data-testid={button}]")).ToBeEnabledAsync();
          await SpanishShould.AssertOneLineAsync(page, $"[data-testid={button}]");
        }
      }, Screens.Viewports, theme, new Dictionary<string, string> { ["hoss-settings"] = $$"""{"language":"{{language}}"}""" }, touch: false);
  }

  [Fact]
  public async Task OpenALobbyWithFriendsWhileOnlyBotTablesAreFull()
  {
    using var api = app.Api();
    await NewGame.CreateAsync(api);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator("input#name").FillAsync("Alice");
    using var full = app.WithTableLimits(bots: 1, friends: 1000);
    await StartAsync(page, "bots");

    await page.ClickAsync("[data-testid=tables-full-friends]");

    await Assertions.Expect(page).ToHaveURLAsync(new Regex(@"/games/\d+\?playerId=1$"), new() { Timeout = 15_000 });
  }

  [Fact]
  public async Task OpenTheTableOnTryAgainOnceThereIsRoom()
  {
    using var api = app.Api();
    await NewGame.CreateAsync(api);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator("input#name").FillAsync("Alice");

    using (app.WithTableLimits(bots: 1, friends: 1))
    {
      await StartAsync(page, "bots");
      await Assertions.Expect(page.Locator("[data-testid=tables-full]")).ToBeVisibleAsync();
    }
    await page.ClickAsync("[data-testid=tables-full-retry]");

    await Assertions.Expect(page).ToHaveURLAsync(new Regex(@"/games/\d+/play\?playerId=1$"), new() { Timeout = 15_000 });
  }

  private static async Task StartAsync(IPage page, string way)
  {
    await page.ClickAsync(way switch { "friends" => "[data-testid=play-friends]", "learn" => "[data-testid=learn-to-play]", _ => "[data-testid=play-bots]" });
    if (way == "bots")
      await page.ClickAsync("[data-testid=bot-level-Easy]");
  }
}
