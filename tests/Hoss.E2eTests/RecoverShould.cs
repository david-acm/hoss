namespace Hoss.E2eTests;

/// <summary>
/// When the game's page stops working (#211: the iOS app back from a long pause; on the web, a circuit that failed),
/// Blazor shows <c>#blazor-error-ui</c>. Hoss.Ui's ErrorCard (Layout/ErrorCard.razor.js) reloads the page by itself the
/// first time, at most once a minute, and only when that did not help shows its card: plain words, one TRY AGAIN.
/// Here in a real browser on the website; the iOS app carries the same card and script (index.html).
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class RecoverShould(HossAppFixture app)
{
  // What Blazor does when its app on the page stops (showErrorNotification in blazor.web.js / blazor.webview.js), a
  // moment after the call returns so the reload it starts never cuts the call short.
  private const string BlazorStops = "() => { setTimeout(() => { document.getElementById('blazor-error-ui').style.display = 'block'; }, 0); }";
  private const string Mark = "() => { window.__hossSamePage = true; }";
  private const string SamePage = "() => window.__hossSamePage === true";
  private const string Landing = "[data-testid=play-friends]";
  private const string Card = "#blazor-error-ui";

  [Fact]
  public async Task ReloadThePageByItselfTheFirstTimeTheGameStops()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);

    await ReloadedAsync(page, () => page.EvaluateAsync(BlazorStops));

    await Assertions.Expect(page.Locator(Landing)).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator(Card)).Not.ToBeVisibleAsync();
  }

  [Fact]
  public async Task AskThePlayerWhenTheReloadDidNotHelp()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);
    await ReloadedAsync(page, () => page.EvaluateAsync(BlazorStops));
    await Assertions.Expect(page.Locator(Landing)).ToBeVisibleAsync();
    await page.EvaluateAsync(Mark);

    await page.EvaluateAsync(BlazorStops);

    var card = page.Locator(Card);
    await Assertions.Expect(card).ToBeVisibleAsync();
    await Assertions.Expect(card.GetByRole(AriaRole.Heading, new() { Name = "HOSS NEEDS A MOMENT" })).ToBeVisibleAsync();
    await Assertions.Expect(card.GetByRole(AriaRole.Button, new() { Name = "TRY AGAIN" })).ToBeFocusedAsync();
    (await page.EvaluateAsync<bool>(SamePage)).Should().BeTrue("a second stop within a minute asks instead of reloading");
  }

  [Fact]
  public async Task ReloadWhenThePlayerTapsTryAgain()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);
    await page.EvaluateAsync("() => sessionStorage.setItem('hoss-recover', String(Date.now()))");   // reloaded a moment ago
    await page.EvaluateAsync(BlazorStops);
    await Assertions.Expect(page.Locator(Card)).ToBeVisibleAsync();

    await ReloadedAsync(page, () => page.Locator(Card).GetByRole(AriaRole.Button, new() { Name = "TRY AGAIN" }).ClickAsync());

    await Assertions.Expect(page.Locator(Landing)).ToBeVisibleAsync();
  }

  [Fact]
  public async Task ReloadByItselfAgainOnceAMinuteHasPassed()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await OpenAsync(context);
    await page.EvaluateAsync("() => sessionStorage.setItem('hoss-recover', String(Date.now() - 61000))");

    await ReloadedAsync(page, () => page.EvaluateAsync(BlazorStops));

    await Assertions.Expect(page.Locator(Card)).Not.ToBeVisibleAsync();
  }

  [Theory]
  [InlineData("wood", "rgb(58, 36, 22)")]
  [InlineData("neon", "rgb(10, 10, 26)")]
  public Task CoverTheWholeScreenOnAPhone(string theme, string ground) =>
    Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"15-recover-card-{theme}", "/", async page =>
    {
      await Assertions.Expect(page.Locator(Landing)).ToBeVisibleAsync();
      await page.EvaluateAsync("() => sessionStorage.setItem('hoss-recover', String(Date.now()))");
      await page.EvaluateAsync(BlazorStops);
      var card = page.Locator(Card);
      await Assertions.Expect(card.GetByRole(AriaRole.Button, new() { Name = "TRY AGAIN" })).ToBeInViewportAsync(new() { Ratio = 1 });

      var box = (await card.BoundingBoxAsync())!;
      var viewport = page.ViewportSize!;
      (box.X, box.Y, box.Width, box.Height).Should().Be((0, 0, viewport.Width, viewport.Height), "the card covers the page that stopped");
      // MudBlazor styles Blazor's default banner by its id (an error-red strip, an underlined link): none of it shows.
      (await card.EvaluateAsync<string>("c => getComputedStyle(c).backgroundColor")).Should().Be(ground, "the card lies on the theme's ground");
      (await card.Locator("button").EvaluateAsync<string>("b => getComputedStyle(b).textDecorationLine")).Should().Be("none");
    }, [("mobile", 390, 844), ("se-safari", 375, 553)], theme);

  private static async Task<IPage> OpenAsync(IBrowserContext context)
  {
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await Assertions.Expect(page.Locator(Landing)).ToBeVisibleAsync();
    await page.EvaluateAsync(Mark);
    return page;
  }

  /// <summary>Does <paramref name="action"/> and waits for the page it leads to: a new page, not the one marked.</summary>
  private static async Task ReloadedAsync(IPage page, Func<Task> action)
  {
    var loaded = new TaskCompletionSource();
    void OnLoad(object? sender, IPage loadedPage) => loaded.TrySetResult();
    page.Load += OnLoad;
    try
    {
      await action();
      await loaded.Task.WaitAsync(TimeSpan.FromSeconds(15));
    }
    finally
    {
      page.Load -= OnLoad;
    }
    (await page.EvaluateAsync<bool>(SamePage)).Should().BeFalse("the page was loaded again");
  }
}
