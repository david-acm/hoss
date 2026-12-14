using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests;

/// <summary>
/// On an iPhone the game is drawn edge to edge, in Safari and in the app: the page goes under the notch / Dynamic
/// Island and the home indicator (viewport-fit=cover), the theme's ground fills those bands, and the content keeps
/// clear of them through the theme's <c>--hoss-safe-*</c> insets (env(safe-area-inset-*), or the E2E tests' stand-in).
/// Safari tints its bars with the theme's ground colour (theme-color). DevicesShould checks the layout in a browser.
/// </summary>
public sealed class EdgeToEdgeShould : UiTest
{
  [Theory]
  [InlineData("src/Hoss.Web/Components/App.razor")]
  [InlineData("src/Hoss.Shell/wwwroot/index.html")]
  public void DrawThePageUnderTheNotchAndTheHomeIndicator(string hostPage)
  {
    var page = File.ReadAllText(Path.Combine(RepositoryRoot(), hostPage));

    page.Should().Contain("""<meta name="viewport" content="width=device-width, initial-scale=1.0, viewport-fit=cover" />""");
  }

  [Theory]
  [InlineData("top")]
  [InlineData("right")]
  [InlineData("bottom")]
  [InlineData("left")]
  public void GiveEveryScreenTheInsetsOfTheDevice(string side)
  {
    var cut = Render<HossThemeProvider>();
    var inset = $"--hoss-safe-{side}: max(env(safe-area-inset-{side}, 0px), var(--hoss-safe-area-test-{side}, 0px));";

    cut.Find("style#hoss-theme").TextContent.Contains(inset, StringComparison.Ordinal).Should().BeTrue($"the theme declares {inset}");
  }

  [Fact]
  public void TintTheBrowsersBarsWithTheThemesGround()
  {
    var themes = Services.GetRequiredService<ThemeService>();
    var cut = Render(Page());

    cut.WaitForAssertion(() =>
      cut.Find("meta[name=theme-color]").GetAttribute("content").Should().Be(HossThemes.Wood.Palette.Background));

    cut.InvokeAsync(() => themes.Select("neon"));

    cut.WaitForAssertion(() =>
      cut.Find("meta[name=theme-color]").GetAttribute("content").Should().Be(HossThemes.Neon.Palette.Background));
  }

  /// <summary>The head (as each host renders it) and the theme provider.</summary>
  private static RenderFragment Page() => builder =>
  {
    builder.OpenComponent<HeadOutlet>(0);
    builder.CloseComponent();
    builder.OpenComponent<HossThemeProvider>(1);
    builder.CloseComponent();
  };

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
