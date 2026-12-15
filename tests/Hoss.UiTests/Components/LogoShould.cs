using System.Text.RegularExpressions;
using Hoss.Ui.Components;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Components;

/// <summary>The Iron Marker plaque: one image named Hoss, a Pennsylvania keystone painted from the theme, HOSS set level above the line.</summary>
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
    Gradient(cut, ".spade").Id.Should().Be(Gradient(cut, "text.title").Id, "the spade is lettered like HOSS");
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

  /// <summary>
  /// The plaque is a Pennsylvania keystone (the route marker's silhouette): a level top cut back by a square notch at each
  /// corner, the widest point at the shoulders just under the notches, and straight sides narrowing to a level bottom.
  /// </summary>
  [Fact]
  public void OutlineThePlaqueAsAPennsylvaniaKeystone()
  {
    var rim = Outline(Render<Logo>().Find("path.rim"));

    rim.Should().HaveCount(8, "a top, two notches of two edges each, two sides and a bottom");
    ShouldBeAKeystone(rim);
  }

  [Theory]
  [InlineData("path.field")]
  [InlineData("path.frame")]
  public void InsetTheFieldAndTheFrameInTheSameKeystone(string part)
  {
    var cut = Render<Logo>();
    var rim = Outline(cut.Find("path.rim"));
    var inner = Outline(cut.Find(part));

    inner.Should().HaveCount(8);
    ShouldBeAKeystone(inner);
    inner.Should().OnlyContain(p => Inside(rim, p), $"{part} sits inside the rim");
  }

  [Fact]
  public void KeepTheRuleAndTheRivetsInsideTheFrameWhereTheKeystoneNarrows()
  {
    var cut = Render<Logo>();
    var frame = Outline(cut.Find("path.frame"));

    var rule = cut.Find("line.rule");
    Inside(frame, (Number(rule, "x1"), Number(rule, "y1"))).Should().BeTrue("the rule starts inside the frame");
    Inside(frame, (Number(rule, "x2"), Number(rule, "y2"))).Should().BeTrue("the rule ends inside the frame");
    (Number(rule, "x1") + Number(rule, "x2")).Should().Be(400, "the rule is centred on the plaque");
    var rivets = cut.FindAll("circle.rivet").Select(r => (Number(r, "cx"), Number(r, "cy"))).ToList();
    rivets.Should().HaveCount(4);
    rivets.Where(r => !Inside(frame, r)).Should().BeEmpty("every rivet is set inside the frame");
  }

  /// <summary>
  /// Out of season (no SeasonLook cascaded: off the calendar, or the Christmas flag off) the crest is the spade, as ever.
  /// </summary>
  [Fact]
  public void CrownThePlaqueWithTheSpadeOutOfSeason()
  {
    var cut = Render<Logo>();

    cut.FindAll("path.spade").Should().HaveCount(1);
    cut.FindAll("path.cross").Should().BeEmpty("the cross is for Christmas only");
  }

  /// <summary>
  /// At Christmas a Latin cross takes the spade's place: the same spot and size, lettered in the same brass (or neon tube)
  /// as HOSS; the plaque is still named Hoss.
  /// </summary>
  [Theory]
  [InlineData(SeasonStyle.Folk)]
  [InlineData(SeasonStyle.Arcade)]
  public void CrownThePlaqueWithACrossAtChristmas(SeasonStyle style)
  {
    var spade = Render<Logo>().Find("path.spade");
    var cut = Render<Logo>(p => p.AddCascadingValue(new SeasonLook(Season.Christmas, style)));

    cut.FindAll("path.spade").Should().BeEmpty("the cross replaces the spade");
    var cross = cut.Find("path.cross");
    cross.GetAttribute("transform").Should().Be(spade.GetAttribute("transform"), "the cross sits where the spade does");
    Gradient(cut, "path.cross").Id.Should().Be(Gradient(cut, "text.title").Id, "the cross is lettered like HOSS");
    var points = Outline(cross);
    points.Should().HaveCount(12, "a Latin cross: an upright and a crossbar");
    points.Should().OnlyContain(p => points.Any(q => Math.Abs(q.X + p.X) < .05 && Math.Abs(q.Y - p.Y) < .05), "it is symmetric");
    points.Min(p => p.Y).Should().BeApproximately(-10, 1e-6, "as tall as the spade");
    points.Max(p => p.Y).Should().BeApproximately(10, 1e-6);
    var bar = points.Where(p => Math.Abs(p.X - points.Max(q => q.X)) < 1e-6).Select(p => p.Y).ToList();
    bar.Average().Should().BeLessThan(0, "a Latin cross's crossbar sits above the middle");
    cut.Find("svg[data-testid=logo]").GetAttribute("aria-label").Should().Be("Hoss");
  }

  /// <summary>
  /// In season on wood, snow lies along the keystone's upper edge: across the flat top and on both notches' ledges, never
  /// floating where the old arch was; the holly sits in the left notch.
  /// </summary>
  [Fact]
  public void LaySnowAlongTheKeystonesTopAndNotchesInSeason()
  {
    var cut = Render<Logo>(p => p.AddCascadingValue(new SeasonLook(Season.Christmas, SeasonStyle.Folk)));
    var edge = UpperEdge(Outline(cut.Find("path.rim")));

    var snow = cut.FindAll("[data-testid=logo-season] path.snow").SelectMany(Points).ToList();
    snow.Should().NotBeEmpty();
    snow.Where(p => Distance(edge, p) > 12).Should().BeEmpty("the snow rests on the top and the notches' ledges");
    snow.Min(p => p.X).Should().BeLessThanOrEqualTo(edge[0].X + 2, "it reaches the left ledge");
    snow.Max(p => p.X).Should().BeGreaterThanOrEqualTo(edge[^1].X - 2, "and the right one");

    var holly = cut.Find("[data-testid=logo-season] .holly");
    var notch = edge[1];
    var berries = cut.FindAll(".holly .berry").Select(b => Placed(holly, (Number(b, "cx"), Number(b, "cy")))).ToList();
    berries.Should().HaveCount(3);
    berries.Where(b => Distance([notch], b) > 14).Should().BeEmpty("the holly sits in the left notch");
  }

  [Fact]
  public void StringTheLightsAlongTheKeystonesTopAndNotchesInSeason()
  {
    var cut = Render<Logo>(p => p.AddCascadingValue(new SeasonLook(Season.Christmas, SeasonStyle.Arcade)));
    var edge = UpperEdge(Outline(cut.Find("path.rim")));

    var wire = Points(cut.Find("[data-testid=logo-season] path.wire")).ToList();
    wire.Where(p => Distance(edge, p) > 12).Should().BeEmpty("the wire follows the top and the notches");
    wire.Min(p => p.X).Should().BeLessThanOrEqualTo(edge[0].X + 2, "it starts on the left shoulder");
    wire.Max(p => p.X).Should().BeGreaterThanOrEqualTo(edge[^1].X - 2, "and ends on the right one");

    var bulbs = cut.FindAll("ellipse.bulb").Select(b => (Number(b, "cx"), Number(b, "cy"))).ToList();
    bulbs.Should().HaveCount(10);
    bulbs.Where(b => Distance(edge, b) > 12).Should().BeEmpty("each bulb hangs from the wire");
    bulbs.Count(b => b.Item1 < 200).Should().Be(bulbs.Count(b => b.Item1 > 200), "the string is symmetric");
  }

  /// <summary>The keystone's upper edge, left shoulder to right: the ledge, the notch, the top, the notch, the ledge.</summary>
  private static List<(double X, double Y)> UpperEdge(List<(double X, double Y)> rim)
  {
    var shoulder = rim.Max(p => p.X);
    var shoulderY = rim.Single(p => Same(p.X, shoulder)).Y;
    var upper = rim.Where(p => p.Y <= shoulderY).ToList();
    var left = upper.Single(p => Same(p.X, upper.Min(q => q.X)));
    var start = upper.IndexOf(left);
    return Enumerable.Range(0, upper.Count).Select(i => upper[(start + i) % upper.Count]).ToList();
  }

  private static double Distance(IReadOnlyList<(double X, double Y)> polyline, (double X, double Y) p)
  {
    if (polyline.Count == 1)
      return Math.Sqrt(Math.Pow(p.X - polyline[0].X, 2) + Math.Pow(p.Y - polyline[0].Y, 2));
    var best = double.MaxValue;
    for (var i = 1; i < polyline.Count; i++)
    {
      var (a, b) = (polyline[i - 1], polyline[i]);
      var (dx, dy) = (b.X - a.X, b.Y - a.Y);
      var t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / (dx * dx + dy * dy), 0, 1);
      best = Math.Min(best, Math.Sqrt(Math.Pow(p.X - (a.X + t * dx), 2) + Math.Pow(p.Y - (a.Y + t * dy), 2)));
    }
    return best;
  }

  /// <summary>Every coordinate pair a path names, its curves' control points included.</summary>
  private static IEnumerable<(double X, double Y)> Points(AngleSharp.Dom.IElement path) =>
    Point().Matches(path.GetAttribute("d") ?? "").Select(m =>
      (double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture),
       double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture)));

  /// <summary>A point of a group's child, placed by the group's translate(x y) scale(s).</summary>
  private static (double X, double Y) Placed(AngleSharp.Dom.IElement group, (double X, double Y) p)
  {
    var m = Placement().Match(group.GetAttribute("transform") ?? "");
    m.Success.Should().BeTrue("the sprig is placed with translate(x y) scale(s)");
    var n = (int i) => double.Parse(m.Groups[i].Value, System.Globalization.CultureInfo.InvariantCulture);
    return (n(1) + n(3) * p.X, n(2) + n(3) * p.Y);
  }

  [GeneratedRegex(@"^translate\((-?[\d.]+)[ ,](-?[\d.]+)\) scale\(([\d.]+)\)$")]
  private static partial Regex Placement();

  private static void ShouldBeAKeystone(IReadOnlyList<(double X, double Y)> outline)
  {
    outline.Should().OnlyContain(p => outline.Any(q => Math.Abs(q.X - (400 - p.X)) < .05 && Math.Abs(q.Y - p.Y) < .05),
      "the keystone is symmetric about the plaque's centre, x=200");
    var top = outline.Min(p => p.Y);
    var bottom = outline.Max(p => p.Y);
    var topEdge = Width(outline, top);
    var bottomEdge = Width(outline, bottom);
    var shoulders = outline.Max(p => p.X) - outline.Min(p => p.X);
    var shoulderY = outline.Where(p => Same(p.X, outline.Max(q => q.X))).Single().Y;

    outline.Count(p => Same(p.Y, top)).Should().Be(2, "the top is one level edge");
    outline.Count(p => Same(p.Y, bottom)).Should().Be(2, "the bottom is one level edge");
    topEdge.Should().BeLessThan(shoulders, "a square notch cuts back each top corner");
    outline.Count(p => Same(p.Y, shoulderY)).Should().Be(4, "each notch steps straight out to the shoulder");
    (shoulderY - top).Should().BeLessThan((bottom - top) / 5, "the notches are small, at the very top");
    bottomEdge.Should().BeLessThan(shoulders * .9, "the sides narrow toward the bottom");
    bottomEdge.Should().BeGreaterThan(shoulders * .7, "a gentle taper, so the line still fits");
  }

  private static double Width(IReadOnlyList<(double X, double Y)> outline, double y) =>
    outline.Where(p => Same(p.Y, y)).Max(p => p.X) - outline.Where(p => Same(p.Y, y)).Min(p => p.X);

  /// <summary>Two coordinates are the same point on the plaque: equal within a rounding error.</summary>
  private static bool Same(double a, double b) => Math.Abs(a - b) < 1e-6;

  private static double Number(AngleSharp.Dom.IElement e, string attribute) =>
    double.Parse(e.GetAttribute(attribute)!, System.Globalization.CultureInfo.InvariantCulture);

  /// <summary>A straight-edged outline written as M x,y L x,y ... Z.</summary>
  private static List<(double X, double Y)> Outline(AngleSharp.Dom.IElement path)
  {
    var d = path.GetAttribute("d") ?? "";
    Straight().IsMatch(d).Should().BeTrue($"{path.ClassName} is drawn with straight edges only, not \"{d}\"");
    return Point().Matches(d)
      .Select(m => (double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture),
                    double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture)))
      .ToList();
  }

  /// <summary>Ray casting: inside the polygon, not on or beyond its edge.</summary>
  private static bool Inside(IReadOnlyList<(double X, double Y)> polygon, (double X, double Y) p)
  {
    var inside = false;
    for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
    {
      var (a, b) = (polygon[i], polygon[j]);
      if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X)
        inside = !inside;
    }
    return inside;
  }

  [GeneratedRegex(@"^M[\d.,\s-]+(?:L[\d.,\s-]+)+Z$")]
  private static partial Regex Straight();

  [GeneratedRegex(@"(-?[\d.]+),(-?[\d.]+)")]
  private static partial Regex Point();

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
