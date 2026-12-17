using System.Globalization;
using System.Text.RegularExpressions;
using Hoss.Ui.Components;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Components;

/// <summary>
/// The team marker is a filled dot for your team and a hollow ring for theirs: two shapes no suit (♠♥♦♣) or card
/// has, told apart without colour (filled or empty). The old ◆ read as a diamond. Every screen draws the teams through
/// this one component; the hand history draws it smallest (9px), where the ring's stroke is a touch heavier.
/// </summary>
public sealed partial class TeamMarkerShould : UiTest
{
  private const string Css = "src/Hoss.Ui/Components/TeamMarker/TeamMarker.razor.css";

  [Theory]
  [InlineData(true, "us")]
  [InlineData(false, "them")]
  public void MarkTheTeamForTheEyeOnly(bool us, string team)
  {
    var cut = Render<TeamMarker>(p => p.Add(m => m.Us, us));

    var marker = cut.Find(".team-marker");
    marker.ClassList.Should().Contain(team);
    marker.GetAttribute("aria-hidden").Should().Be("true", "the word beside it (US, THEM, a name) is what is read out");
  }

  [Fact]
  public void DrawOurTeamAsAFilledDot()
  {
    var rule = Rule(Css, ".team-marker.us");

    rule.Should().Contain("background: var(--hoss-team-us)")
      .And.Contain("border-radius: var(--hoss-radius-pill)");
  }

  [Fact]
  public void DrawTheirTeamAsAHollowRing()
  {
    var rule = Rule(Css, ".team-marker.them");

    rule.Should().NotContain("background", "the ring is empty inside")
      .And.Contain("solid var(--hoss-team-them)")
      .And.Contain("border-radius: var(--hoss-radius-pill)")
      .And.Contain("box-sizing: border-box", "the ring keeps the dot's size");
    RingWidth(rule).Should().Be(2);
  }

  [Fact]
  public void DrawNoShapeASuitOrACardHas()
  {
    var css = File.ReadAllText(Path.Combine(RepositoryRoot(), Css));

    css.Should().NotContain("rotate", "a turned square reads as ♦")
      .And.NotContain("mask", "the marker is a plain round shape, no glyph");
  }

  [Fact]
  public void DrawTheRingHeavierAtItsSmallestSize()
  {
    var history = Rule("src/Hoss.Ui/Components/HandHistory/HandHistory.razor.css", ".line ::deep .team-marker");

    history.Should().Contain("width: 9px");
    RingStroke(history).Should().BeGreaterThan(2, "a 2px ring on a 9px dot looks faint");
  }

  /// <summary>The ring's stroke where the marker's own rule sets it: <c>var(--team-ring, 2px)</c>.</summary>
  private static double RingWidth(string rule)
  {
    var match = Regex.Match(rule, @"border: var\(--team-ring, (?<px>[\d.]+)px\) solid");
    match.Success.Should().BeTrue($"the ring's stroke is the --team-ring knob with a default ({rule})");
    return double.Parse(match.Groups["px"].Value, CultureInfo.InvariantCulture);
  }

  private static double RingStroke(string rule)
  {
    var match = Regex.Match(rule, @"--team-ring: (?<px>[\d.]+)px");
    match.Success.Should().BeTrue($"the smallest marker sets its ring's stroke ({rule})");
    return double.Parse(match.Groups["px"].Value, CultureInfo.InvariantCulture);
  }

  private static string Rule(string file, string selector)
  {
    var css = File.ReadAllText(Path.Combine(RepositoryRoot(), file));
    var matches = Regex.Matches(css, $@"(?:^|[}}\n])\s*{Regex.Escape(selector)}\s*\{{(?<body>[^}}]*)\}}");
    matches.Should().NotBeEmpty($"{file} has a rule for {selector}");
    return Whitespace().Replace(string.Join(" ", matches.Select(m => m.Groups["body"].Value)), " ");
  }

  [GeneratedRegex(@"\s+")]
  private static partial Regex Whitespace();

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
