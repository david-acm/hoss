using Hoss.Ui.Theme;

namespace Hoss.E2eTests;

/// <summary>
/// What's new in a real browser: a fresh browser gets the "New since you last played" card on the landing page, opens
/// the notes from it, and does not get the card again; a dismissed card stays dismissed. The card, the sheet and the
/// game info sheet's notes fit every supported screen in both themes without the page scrolling.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class WhatsNewShould(HossAppFixture app)
{
  private const string Card = "[data-testid=whats-new-card]";

  private async Task<IPage> FreshLandingAsync(IBrowserContext context)
  {
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator("[data-testid=play-friends]").WaitForAsync();
    return page;
  }

  [Fact]
  public async Task OfferTheNewNotesOnceToAFreshBrowser()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 } });
    var page = await FreshLandingAsync(context);

    await Assertions.Expect(page.Locator(Card)).ToContainTextAsync("NEW SINCE YOU LAST PLAYED");
    await page.ClickAsync("[data-testid=whats-new-open]");
    var sheet = page.Locator("[data-testid=whats-new-sheet]");
    await Assertions.Expect(sheet).ToContainTextAsync("WHAT'S NEW");
    (await sheet.Locator("[data-testid=whats-new-note]").CountAsync()).Should().BePositive();
    await page.ClickAsync("[data-testid=whats-new-close]");
    await Assertions.Expect(sheet).ToBeHiddenAsync();
    await Assertions.Expect(page.Locator(Card)).ToBeHiddenAsync();

    await page.ReloadAsync();
    await page.Locator("[data-testid=play-friends]").WaitForAsync();
    await Assertions.Expect(page.Locator("[data-testid=whats-new-link]")).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator(Card)).ToBeHiddenAsync();
  }

  [Fact]
  public async Task KeepADismissedCardDismissed()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await FreshLandingAsync(context);

    await page.ClickAsync("[data-testid=whats-new-dismiss]");
    await Assertions.Expect(page.Locator(Card)).ToBeHiddenAsync();

    var again = await FreshLandingAsync(context);
    await Assertions.Expect(again.Locator("[data-testid=whats-new-link]")).ToBeVisibleAsync();
    await Assertions.Expect(again.Locator(Card)).ToBeHiddenAsync();
  }

  public static TheoryData<string> Themes() => ["wood", "neon"];

  private static readonly (string Name, int Width, int Height)[] Screens_ = [.. Screens.Viewports, .. Screens.Phones];

  [Theory]
  [MemberData(nameof(Themes))]
  public Task FitTheLandingPageWithTheNewCard(string theme) =>
    Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"14-whats-new-card-{theme}", "/", async page =>
    {
      await page.Locator("input[placeholder='Your name']").FillAsync("Alexandra");
      await page.EvaluateAsync("document.activeElement?.blur()");   // the keyboard closed: the whole landing (typing: JoinByCodeShould)
      await Assertions.Expect(page.Locator(Card)).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=code-join]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=whats-new-link]")).ToBeInViewportAsync(new() { Ratio = 1 });
    }, Screens_, theme, touch: false);

  public static TheoryData<string, Season> ThemesAndSeasons() =>
    new() { { "wood", Season.None }, { "neon", Season.None }, { "wood", Season.Christmas }, { "neon", Season.Christmas } };

  /// <summary>
  /// Headlines of every length up to a note title's 60 characters, a word at a time, so one of them wraps right where the
  /// dismiss button sits ("Shake your phone for a blizzard" once ran under it on neon at 1920x1080).
  /// </summary>
  private static readonly string[] Headlines =
  [
    "Shake your phone for a blizzard",
    .. Enumerable.Range(1, 12).Select(n => string.Join(' ', "Snow falls harder when you shake the phone a few more times here today".Split(' ').Take(n))),
  ];

  /// <summary>
  /// The card's headline, written as each of <see cref="Headlines"/>: every line of it, and the button it is on, stays
  /// clear of the dismiss button. Answers what overlaps, if anything.
  /// </summary>
  private const string HeadlineOverlaps = """
    titles => {
      const head = document.querySelector('[data-testid=whats-new-headline]');
      const open = document.querySelector('[data-testid=whats-new-open]');
      const x = document.querySelector('[data-testid=whats-new-dismiss]').getBoundingClientRect();
      const meets = r => r.width > 0 && r.left < x.right && r.right > x.left && r.top < x.bottom && r.bottom > x.top;
      const out = [];
      for (const title of titles) {
        head.firstChild.nodeValue = title;
        const range = document.createRange();
        range.selectNodeContents(head);
        if ([...range.getClientRects()].some(meets)) out.push(`"${title}": its text runs under the dismiss button`);
        else if (meets(open.getBoundingClientRect())) out.push(`"${title}": its button reaches into the dismiss button`);
      }
      return out;
    }
    """;

  [Theory]
  [MemberData(nameof(ThemesAndSeasons))]
  public async Task WrapAnyHeadlineClearOfTheDismissButton(string theme, Season season)
  {
    using var _ = app.InSeason(season);
    var found = new List<string>();
    foreach (var (name, width, height) in new[] { Screens.Viewports[0], Screens.Phones[0], Screens.Viewports[1], Screens.Viewports[2] })
    {
      await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = width, Height = height } });
      await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
      var page = await FreshLandingAsync(context);
      await page.Locator(Card).WaitForAsync();
      await page.EvaluateAsync("document.fonts.ready");

      foreach (var overlap in await page.EvaluateAsync<string[]>(HeadlineOverlaps, Headlines))
        found.Add($"{name} {width}x{height}: {overlap}");

      // Close-ups of the card with the longest headline and with the one that bit (test-results/screenshots).
      System.IO.Directory.CreateDirectory(Screens.Directory);
      foreach (var (slug, title) in new[] { ("longest", Headlines[^1]), ("blizzard", Headlines[0]) })
      {
        await page.EvaluateAsync("t => document.querySelector('[data-testid=whats-new-headline]').firstChild.nodeValue = t", title);
        await page.Locator(Card).ScreenshotAsync(new()
        {
          Path = Path.Combine(Screens.Directory, $"14-whats-new-headline-{slug}-{theme}-{season.ToString().ToLowerInvariant()}-{name}.png"),
          Animations = ScreenshotAnimations.Disabled,
        });
      }
    }

    found.Should().BeEmpty($"every headline wraps clear of the dismiss button ({theme}, {season}), yet:\n{string.Join("\n", found)}\n");
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public Task FitTheWhatsNewSheet(string theme) =>
    Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"14-whats-new-sheet-{theme}", "/", async page =>
    {
      await page.ClickAsync("[data-testid=whats-new-link]");
      await Assertions.Expect(page.Locator("[data-testid=whats-new-close]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=whats-new-note]").First).ToBeInViewportAsync();
    }, Screens_, theme, touch: false);

  [Theory]
  [MemberData(nameof(Themes))]
  public async Task UnfoldTheNotesInTheGameInfoSheet(string theme)
  {
    using var api = app.Api();
    var (code, viewer) = await DesktopShould.IntoTheSecondTrickAsync(api);

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"14-whats-new-info-{theme}", $"/games/{code}/play?playerId={viewer}", async page =>
    {
      await page.ClickAsync("[data-testid=game-info]");
      await page.ClickAsync("[data-testid=whats-new-row]");
      var note = page.Locator("[data-testid=game-info-sheet] [data-testid=whats-new-note]").First;
      await note.ScrollIntoViewIfNeededAsync();
      await Assertions.Expect(note).ToBeInViewportAsync();
    }, [Screens.Viewports[0], Screens.Viewports[1]], theme);
  }
}
