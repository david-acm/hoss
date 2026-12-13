using System.Text.RegularExpressions;
using Hoss.Ui.Components;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Components;

/// <summary>The Iron Marker plaque: one image named Hoss, painted from the theme, its arc its own on every page.</summary>
public sealed partial class LogoShould : UiTest
{
  [Fact]
  public void NameItselfHoss()
  {
    var logo = Render<Logo>().Find("svg[data-testid=logo]");

    logo.GetAttribute("role").Should().Be("img");
    logo.GetAttribute("aria-label").Should().Be("Hoss");
  }

  [Fact]
  public void SetHossOnAnArcAboveTheLine()
  {
    var cut = Render<Logo>();

    cut.Find("textPath").TextContent.Should().Be("HOSS");
    cut.Find("[data-testid=logo-line]").TextContent.Should().Be("BID BIG. GO HOSS.");
  }

  [Fact]
  public void GiveEachLogoOnThePageItsOwnArc()
  {
    var first = Render<Logo>();
    var second = Render<Logo>();

    var (a, b) = (first.Find("defs path").Id, second.Find("defs path").Id);
    a.Should().NotBeNullOrEmpty().And.NotBe(b);
    first.Find("textPath").GetAttribute("href").Should().Be($"#{a}");
    second.Find("textPath").GetAttribute("href").Should().Be($"#{b}");
  }

  /// <summary>No paint or type in the markup: each part takes a class, and the classes take the theme's variables.</summary>
  [Fact]
  public void LeaveItsPaintAndTypeToTheTheme()
  {
    var cut = Render<Logo>();
    string[] painted = ["fill", "stroke", "font-family", "font-size", "font-weight", "letter-spacing", "filter", "style", "color"];

    cut.FindAll("svg, svg *").SelectMany(e => e.Attributes).Select(a => a.Name)
      .Should().NotContain(painted);

    var css = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Hoss.Ui", "Components", "Logo", "Logo.razor.css"));
    var declarations = Painted().Matches(css).Select(m => m.Value.Trim()).ToList();
    declarations.Should().NotBeEmpty().And.OnlyContain(d => d.Contains("var(--hoss-"), "every paint and type value is a theme token");
  }

  [GeneratedRegex(@"(?<![\w-])(?:fill|stroke|font-family|font-size|letter-spacing|filter)\s*:[^;]*;")]
  private static partial Regex Painted();

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
