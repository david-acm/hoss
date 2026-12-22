using System.Net.Http.Json;
using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.JoinGame;
using Hoss.Ui.Records;

namespace Hoss.E2eTests;

/// <summary>
/// Records (flag <c>Records</c>, owner decision 6) in a real browser: the game-won screen counts the finished game on
/// this device once (a reload counts nothing more) and says NEW BEST, and the landing page's Records link opens the card
/// kept on this device. Both screens at the three supported sizes, without scrolling.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class RecordCardShould(HossAppFixture app)
{
  private const int MaxHands = 60;

  /// <summary>A device that already won one game (code 1): this win makes two in a row, a new best.</summary>
  private static readonly RecordBook OneWinBefore = RecordBook.Empty with { Played = 1, Won = 1, Streak = 1, LongestStreak = 1, Counted = [1] };

  [Fact]
  public async Task CountTheFinishedGameOnceAndSayNewBestOnTheGameWonScreen()
  {
    using var flag = app.WithFeature(HossFeatures.Records);
    var (code, alice) = await FinishedGameAsync();
    var stored = new Dictionary<string, string> { [RecordMemory.StorageKey] = JsonSerializer.Serialize(OneWinBefore, JsonSerializerOptions.Web) };

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "records-game-won", $"/games/{code}/play?playerId={alice}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=won-headline]")).ToHaveTextAsync("WE WIN!");
      await Assertions.Expect(page.Locator("[data-testid=won-new-best]")).ToHaveTextAsync("NEW BEST · 2 wins in a row");
    }, storage: stored);

    // One phone: the game counts once, however often the screen is drawn; the feat it earned shows once, as a toast.
    var (_, width, height) = Screens.Viewports[0];
    var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = width, Height = height } });
    await SeatBook.RememberIn(context, $"/games/{code}/play?playerId={alice}");
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.EvaluateAsync("([key, value]) => localStorage.setItem(key, value)", new[] { RecordMemory.StorageKey, stored[RecordMemory.StorageKey] });
    await page.GotoAsync($"/games/{code}/play?playerId={alice}");
    await Assertions.Expect(page.Locator("[data-testid=won-new-best]")).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator("[data-testid=feat-toast]")).ToContainTextAsync("Won without a set");   // North-South never set
    await page.ScreenshotAsync(new() { Path = Path.Combine(Screens.Directory, "records-feat-toast-mobile.png"), Animations = ScreenshotAnimations.Allow });
    var first = await RecordAsync(page);
    (first.Played, first.Won, first.LongestStreak).Should().Be((2, 2, 2));
    first.Counted.Should().Equal(1, int.Parse(code));

    await page.ReloadAsync();
    await Assertions.Expect(page.Locator("[data-testid=won-headline]")).ToHaveTextAsync("WE WIN!");
    await Assertions.Expect(page.Locator("[data-testid=history-row]").Last).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator("[data-testid=won-new-best]")).ToHaveCountAsync(0);
    await Assertions.Expect(page.Locator("[data-testid=feat-toast]")).ToHaveCountAsync(0);
    (await RecordAsync(page)).Should().BeEquivalentTo(first);
    await context.CloseAsync();
  }

  /// <summary>
  /// The feat toast over the top of the game-won screen stays clear of the corner bar (Sound, Settings, Send feedback)
  /// and of a top-left corner icon when the screen has one, at the three supported sizes in both themes, and adds no
  /// scroll. On a phone it used to run under the bar, with "Won without a set" partly behind the Sound button.
  /// </summary>
  [Fact]
  public async Task KeepTheFeatToastClearOfTheCornerBar()
  {
    using var flag = app.WithFeature(HossFeatures.Records);
    var (code, alice) = await FinishedGameAsync();
    var path = $"/games/{code}/play?playerId={alice}";
    var stored = JsonSerializer.Serialize(OneWinBefore, JsonSerializerOptions.Web);

    foreach (var theme in new[] { "wood", "neon" })
      foreach (var (name, width, height) in Screens.Viewports)
      {
        var at = $"{name} {width}x{height} ({theme})";
        await using var context = await app.Browser.NewContextAsync(new()
        {
          BaseURL = app.BaseUrl,
          ViewportSize = new() { Width = width, Height = height },
          ReducedMotion = ReducedMotion.Reduce,   // the toast fades in place, so its box is where it settles
        });
        await SeatBook.RememberIn(context, path);
        await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
        // A fresh device each time (its own storage): the game counts here for the first time and earns the feat.
        await context.AddInitScriptAsync(
          $"if (!localStorage.getItem({JsonSerializer.Serialize(RecordMemory.StorageKey)})) localStorage.setItem({JsonSerializer.Serialize(RecordMemory.StorageKey)}, {JsonSerializer.Serialize(stored)});");
        var page = await context.NewPageAsync();
        await page.GotoAsync(path);
        var toast = page.Locator("[data-testid=feat-toast]");
        await Assertions.Expect(toast).ToContainTextAsync("Won without a set");
        await page.EvaluateAsync("document.fonts.ready");

        var overlaps = await page.EvaluateAsync<string[]>(ToastOverlaps);
        overlaps.Should().BeEmpty($"the feat toast stays clear of the screen's corners at {at}");
        (await page.EvaluateAsync<bool>("() => document.documentElement.scrollHeight <= innerHeight && document.documentElement.scrollWidth <= innerWidth"))
          .Should().BeTrue($"the game-won screen with the feat toast does not scroll at {at}");
        await page.ScreenshotAsync(new() { Path = Path.Combine(Screens.Directory, $"records-feat-toast-{theme}-{name}.png") });
      }
  }

  /// <summary>What the feat toast's box meets: the corner bar, and the top-left corner icon where the screen has one.</summary>
  private const string ToastOverlaps = """
    () => {
      const t = document.querySelector('[data-testid=feat-toast]').getBoundingClientRect();
      return ['corner-bar', 'home-corner'].filter(id => {
        const e = document.querySelector(`[data-testid=${id}]`);
        if (!e) return false;
        const r = e.getBoundingClientRect();
        return r.width > 0 && t.left < r.right && r.left < t.right && t.top < r.bottom && r.top < t.bottom;
      }).map(id => {
        const r = document.querySelector(`[data-testid=${id}]`).getBoundingClientRect();
        return `${id} [${Math.round(r.left)},${Math.round(r.top)} ${Math.round(r.width)}x${Math.round(r.height)}] under the toast [${Math.round(t.left)},${Math.round(t.top)} ${Math.round(t.width)}x${Math.round(t.height)}]`;
      });
    }
    """;

  [Fact]
  public async Task OpenTheRecordKeptOnThisDeviceFromTheLandingPage()
  {
    using var flag = app.WithFeature(HossFeatures.Records);
    var record = RecordBook.Empty with
    {
      Played = 14, Won = 9, HossesCalled = 4, HossesMade = 3, DoubleHossesCalled = 1, DoubleHossesMade = 1, SetsOnThem = 5,
      BestComeback = 18, Streak = 2, LongestStreak = 4, Feats = [Feat.FirstHoss, Feat.ComebackFrom15], Counted = [1, 2, 3],
    };
    var stored = new Dictionary<string, string> { [RecordMemory.StorageKey] = JsonSerializer.Serialize(record, JsonSerializerOptions.Web) };

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "records-card", "/", async page =>
    {
      await page.ClickAsync("[data-testid=records-link]");
      await Assertions.Expect(page.Locator("[data-testid=records-kept]")).ToHaveTextAsync("Kept on this device");
      await Assertions.Expect(page.Locator("[data-testid=records-hosses]")).ToContainTextAsync("3 of 4");
      await Assertions.Expect(page.Locator("[data-testid=records-comeback]")).ToContainTextAsync("18 down");
      await Assertions.Expect(page.Locator("[data-testid=records-feat][data-earned=true]")).ToHaveCountAsync(2);
    }, storage: stored);
  }

  [Fact]
  public async Task KeepTheLandingPageFromScrollingOnShortPhonesWithTheRecordsLink()
  {
    using var flag = app.WithFeature(HossFeatures.Records);

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, "records-landing", "/", async page =>
      await Assertions.Expect(page.Locator("[data-testid=records-link]")).ToBeVisibleAsync(), Screens.Phones);
  }

  [Fact]
  public async Task ShowNoRecordsLinkWhileTheFlagIsOff()
  {
    var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeVisibleAsync();

    await Assertions.Expect(page.Locator("[data-testid=records-link]")).ToHaveCountAsync(0);
    await context.CloseAsync();
  }

  private static async Task<RecordBook> RecordAsync(IPage page) =>
    JsonSerializer.Deserialize<RecordBook>(
      await page.EvaluateAsync<string>($"() => localStorage.getItem('{RecordMemory.StorageKey}')"), JsonSerializerOptions.Web)!;

  /// <summary>Four people play a game to the end through the API (as SummaryShould does): North-South (Alice's side) win.</summary>
  private async Task<(string Code, int Alice)> FinishedGameAsync()
  {
    using var api = app.Api();
    var code = await SummaryShould.CreateGameAsync(api);
    var ids = new Dictionary<int, int>();
    foreach (var (name, team) in new[] { ("Alice", "NorthSouth"), ("Bob", "EastWest"), ("Carol", "NorthSouth"), ("Dave", "EastWest") })
    {
      var joined = await SummaryShould.ReadAsync<JoinGameResponse>(await api.PostAsJsonAsync($"/api/games/{code}/players", new { name, team }));
      ids[joined.Seat] = joined.PlayerId;
    }

    foreach (var id in ids.Values)
      (await api.PostAsync($"/api/games/{code}/players/{id}/ready", null)).EnsureSuccessStatusCode();

    for (var hand = 1; (await SummaryShould.GameAsync(api, code)).Stage != GameStage.Finished; hand++)
    {
      hand.Should().BeLessThan(MaxHands);
      await SummaryShould.PlayHandAsync(api, code, ids);
    }

    return (code, ids[0]);
  }
}
