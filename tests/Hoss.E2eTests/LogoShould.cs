using Hoss.Features.GetFeatures;
using Hoss.Ui.Theme;

namespace Hoss.E2eTests;

/// <summary>
/// The Iron Marker plaque titles the landing page in both themes: whole on screen, clear of the feedback button's
/// corner, and the page still fits without scrolling from the shortest phone to a large desktop.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class LogoShould(HossAppFixture app)
{
  private static readonly (string Name, int Width, int Height)[] Sizes =
  [
    ("mobile", 390, 844),
    ("se-safari", 375, 553),
    ("android-tall", 360, 800),
    ("medium", 1280, 800),
    ("large", 1920, 1080),
  ];

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public Task TitleTheLandingPageWithoutScrolling(string theme) =>
    Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"13-landing-logo-{theme}", "/", async page =>
    {
      var logo = page.Locator("h1 [data-testid=logo]");
      await Assertions.Expect(logo).ToHaveAttributeAsync("aria-label", "Hoss");
      await Assertions.Expect(logo).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeInViewportAsync(new() { Ratio = 1 });

      var plaque = (await logo.BoundingBoxAsync())!;
      var button = (await page.Locator("[data-testid=feedback-button]").BoundingBoxAsync())!;
      var overlaps = plaque.X < button.X + button.Width && button.X < plaque.X + plaque.Width
                  && plaque.Y < button.Y + button.Height && button.Y < plaque.Y + plaque.Height;
      overlaps.Should().BeFalse("the feedback button keeps the top-right corner to itself");
    }, Sizes, theme, touch: false);

  /// <summary>
  /// Every landing size the owner checks: the phones (iPhone 15, the iOS app's 393x852 drawn edge to edge under the
  /// Dynamic Island, iPhone SE in Safari, a small Android), the desktops and the tablets held upright (iPad mini, iPad Pro
  /// 13: the phone's page scaled up, HossTheme.TabletZoom); each with the plaque's least height (owner: "a bit bigger",
  /// about a fifth over what it was: 99, 100, 52, 52, 128 and 205 px; a tablet's is at least the large desktop's).
  /// </summary>
  private static readonly (string Name, int Width, int Height, int LogoAtLeast, Screens.SafeArea? SafeArea)[] LandingSizes =
  [
    ("mobile", 390, 844, 116, null),
    ("ios-app", 393, 852, 116, Screens.SafeArea.DynamicIsland),
    ("se-safari", 375, 553, 60, null),
    ("android-small", 360, 640, 60, null),
    ("medium", 1280, 800, 148, null),
    ("large", 1920, 1080, 236, null),
    ("ipad-mini", 744, 1133, 236, null),
    ("ipad-pro-13", 1032, 1376, 236, null),
  ];

  /// <summary>The air between the name field and PLAY WITH FRIENDS (owner: "some padding" between them).</summary>
  private const int NameToTilesAtLeast = 14;

  public static TheoryData<string, Season, bool> LandingLooks()
  {
    var looks = new TheoryData<string, Season, bool>();
    foreach (var theme in new[] { "wood", "neon" })
      foreach (var season in new[] { Season.None, Season.Christmas })
        foreach (var news in new[] { true, false })
          looks.Add(theme, season, news);
    return looks;
  }

  /// <summary>
  /// The plaque is a good size, clear of the corner bar, and the name field has room above the two tiles, with every
  /// landing extra on (LEARN TO PLAY, Records, the season's snow caps and wise men, with or without "New since you last
  /// played"), and the page still fits without scrolling.
  /// </summary>
  [Theory]
  [MemberData(nameof(LandingLooks))]
  public async Task GiveThePlaqueAndTheNameRoom(string theme, Season season, bool news)
  {
    using var flags = app.WithFlags(HossFeatures.LearnMode, HossFeatures.Records);
    using var _ = app.InSeason(season);
    var measured = new List<string>();
    var problems = new List<string>();
    foreach (var (name, width, height, logoAtLeast, safeArea) in LandingSizes)
      await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"13-landing-room-{theme}-{season}-{(news ? "news" : "plain")}", "/", async page =>
      {
        await page.Locator("[data-testid=play-friends]").WaitForAsync();
        var card = page.Locator("[data-testid=whats-new-card]");
        if (news)
          await Assertions.Expect(card).ToBeVisibleAsync();
        else
        {
          await page.ClickAsync("[data-testid=whats-new-dismiss]");
          await Assertions.Expect(card).ToBeHiddenAsync();
        }

        foreach (var testId in new[] { "play-friends", "play-bots", "code-join", "learn-to-play", "records-link", "legal-links" })
          await Assertions.Expect(page.Locator($"[data-testid={testId}]")).ToBeInViewportAsync(new() { Ratio = 1 });
        if (safeArea is not null)
          await Screens.AssertClearOfSafeAreaAsync(page, safeArea, name);

        var logo = (await page.Locator("h1 [data-testid=logo]").BoundingBoxAsync())!;
        var gap = await page.EvaluateAsync<double>("""
          () => document.querySelector('[data-testid=play-friends]').getBoundingClientRect().top
              - document.getElementById('name').closest('.mud-input').getBoundingClientRect().bottom
          """);
        measured.Add($"{name}: logo {logo.Height:0}px, name to tiles {gap:0}px");
        if (logo.Height < logoAtLeast)
          problems.Add($"{name}: the plaque is {logo.Height:0}px tall, under {logoAtLeast}px");
        if (gap < NameToTilesAtLeast)
          problems.Add($"{name}: {gap:0}px between the name field and PLAY WITH FRIENDS, under {NameToTilesAtLeast}px");
        var bar = (await page.Locator(FeedbackShould.Corner).BoundingBoxAsync())!;
        if (logo.X < bar.X + bar.Width && bar.X < logo.X + logo.Width && logo.Y < bar.Y + bar.Height && bar.Y < logo.Y + logo.Height)
          problems.Add($"{name}: the plaque ({logo.X:0},{logo.Y:0} {logo.Width:0}x{logo.Height:0}) reaches under the corner bar ({bar.X:0},{bar.Y:0} {bar.Width:0}x{bar.Height:0})");
      }, [(name, width, height)], theme, touch: false, safeArea: safeArea);

    problems.Should().BeEmpty($"measured {string.Join("; ", measured)}");
  }

  [Theory]
  [InlineData("link[rel=icon][type='image/svg+xml']", "image/svg+xml")]
  [InlineData("link[rel=icon][type='image/png']", "image/png")]
  [InlineData("link[rel=apple-touch-icon]", "image/png")]
  public async Task ServeTheIconsThePageLinks(string link, string type)
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");

    var href = await page.Locator(link).GetAttributeAsync("href");
    var response = await page.APIRequest.GetAsync(href!);

    response.Status.Should().Be(200);
    response.Headers["content-type"].Should().StartWith(type);
  }

  [Theory]
  [InlineData("link[rel=icon][type='image/svg+xml']", "image/svg+xml")]
  [InlineData("link[rel=icon][type='image/png']", "image/png")]
  [InlineData("link[rel=apple-touch-icon]", "image/png")]
  public async Task ServeTheChristmasIconsThePageLinksInSeason(string link, string type)
  {
    using var season = app.InSeason(Season.Christmas);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");

    var href = await page.Locator(link).GetAttributeAsync("href");
    var response = await page.APIRequest.GetAsync(href!);

    href.Should().StartWith("icons/christmas/");
    response.Status.Should().Be(200);
    response.Headers["content-type"].Should().StartWith(type);
  }
}
