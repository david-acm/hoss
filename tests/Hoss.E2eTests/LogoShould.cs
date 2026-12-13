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
}
