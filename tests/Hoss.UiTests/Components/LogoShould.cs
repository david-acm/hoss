using System.Text.RegularExpressions;
using Hoss.Ui.Components;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Components;

/// <summary>The Iron Marker plaque: one image named Hoss, painted from the theme, HOSS set level above the line.</summary>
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
  public void SetHossInAStraightLineAboveTheLine()
  {
    var cut = Render<Logo>();

    cut.FindAll("textPath").Should().BeEmpty("HOSS is set level, not on an arc");
    var title = cut.Find("text.title");
    title.TextContent.Should().Be("HOSS");
    title.GetAttribute("x").Should().Be("200", "centred on the plaque");
    cut.Find("[data-testid=logo-line]").TextContent.Should().Be("BID BIG. GO HOSS.");
  }

  [Fact]
  public void RuleAStraightLineBetweenHossAndTheLine()
  {
    var cut = Render<Logo>();

    var rule = cut.Find("line.rule");
    rule.GetAttribute("y1").Should().Be(rule.GetAttribute("y2"), "the rule is level, like HOSS above it");
    var y = (string? v) => double.Parse(v!, System.Globalization.CultureInfo.InvariantCulture);
    y(cut.Find("text.title").GetAttribute("y")).Should().BeLessThan(y(rule.GetAttribute("y1")));
    y(rule.GetAttribute("y1")).Should().BeLessThan(y(cut.Find("[data-testid=logo-line]").GetAttribute("y")));
  }

  [Fact]
  public void DrawNoArcForItsLettering()
  {
    Render<Logo>().FindAll("defs").Should().BeEmpty("with HOSS level there is no path to share between two logos");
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
