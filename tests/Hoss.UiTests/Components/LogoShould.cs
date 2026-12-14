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

  /// <summary>
  /// Polished brass (design A): a sheen on the rim, a gradient on HOSS and the spade, domed rivets. Each is a gradient
  /// of this plaque's own, so two plaques on a page never borrow each other's (a hidden one would paint nothing).
  /// </summary>
  [Fact]
  public void DrawItsBrassWithGradientsOfItsOwn()
  {
    var cut = Render<Logo>();

    Gradient(cut, ".rim").TagName.Should().BeEquivalentTo("linearGradient");
    Gradient(cut, "text.title").TagName.Should().BeEquivalentTo("linearGradient");
    Gradient(cut, ".spade").Should().BeSameAs(Gradient(cut, "text.title"), "the spade is lettered like HOSS");
    var rivets = cut.FindAll("circle.rivet");
    rivets.Should().HaveCount(4);
    rivets.Should().OnlyContain(r => Gradient(cut, r).TagName.Equals("radialGradient", StringComparison.OrdinalIgnoreCase), "the rivets are domed");
  }

  [Fact]
  public void GiveEachPlaqueItsOwnGradientIds()
  {
    var first = Render<Logo>();
    var second = Render<Logo>();

    var ids = (IRenderedComponent<Logo> cut) => cut.FindAll("defs [id]").Select(e => e.Id).ToList();
    ids(first).Should().NotBeEmpty().And.OnlyHaveUniqueItems();
    ids(first).Should().NotIntersectWith(ids(second));
  }

  /// <summary>
  /// No paint or type in the markup: each part takes a class, and the classes take the theme's variables. The one paint
  /// an attribute carries is a reference to the plaque's own gradient, whose stops take their colours from the theme.
  /// </summary>
  [Fact]
  public void LeaveItsPaintAndTypeToTheTheme()
  {
    var cut = Render<Logo>();
    string[] painted = ["fill", "stroke", "font-family", "font-size", "font-weight", "letter-spacing", "filter", "style", "color", "stop-color", "stop-opacity"];

    var attributes = cut.FindAll("svg, svg *").SelectMany(e => e.Attributes).Where(a => painted.Contains(a.Name)).ToList();
    attributes.Should().OnlyContain(a => (a.Name == "fill" || a.Name == "stroke") && OwnGradient().IsMatch(a.Value),
      "a part may only point at a gradient");

    var css = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Hoss.Ui", "Components", "Logo", "Logo.razor.css"));
    var declarations = Painted().Matches(css).Select(m => m.Value.Trim()).ToList();
    declarations.Should().NotBeEmpty().And.OnlyContain(d => d.Contains("var(--hoss-"), "every paint and type value is a theme token");
    declarations.Should().Contain(d => d.StartsWith("stop-color"), "the gradients' stops are painted from the theme");
  }

  private static AngleSharp.Dom.IElement Gradient(IRenderedComponent<Logo> cut, string part) => Gradient(cut, cut.Find(part));

  private static AngleSharp.Dom.IElement Gradient(IRenderedComponent<Logo> cut, AngleSharp.Dom.IElement part)
  {
    var paint = part.GetAttribute("fill") ?? "";
    var id = OwnGradient().Match(paint);
    id.Success.Should().BeTrue($"{part.ClassName} is filled with a gradient, not {paint}");
    return cut.Find($"svg defs #{id.Groups[1].Value}");
  }

  [GeneratedRegex(@"^url\(#([\w-]+)\)$")]
  private static partial Regex OwnGradient();

  [GeneratedRegex(@"(?<![\w-])(?:fill|stroke|stop-color|font-family|font-size|letter-spacing|filter)\s*:[^;]*;")]
  private static partial Regex Painted();

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
