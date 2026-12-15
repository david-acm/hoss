using System.Text.RegularExpressions;

namespace Hoss.UiTests.Seasons;

/// <summary>
/// The wise men's walk stays cheap and quiet: it animates only transforms and opacity (no layout, no paint of a new
/// shape), it stands still under reduced motion, and it pauses while the page is hidden.
/// </summary>
public sealed partial class WiseMenStylesShould
{
  private static readonly string Css = File.ReadAllText(Path.Combine(Root(), "src", "Hoss.Ui", "Components", "Season", "WiseMen.razor.css"));

  [Fact]
  public void AnimateOnlyTransformsAndOpacity()
  {
    var frames = Keyframes().Matches(Css);
    frames.Count.Should().BeGreaterThanOrEqualTo(4, "the ride, the step, the knee and the swing at least");

    var properties = frames.SelectMany(f => Property().Matches(f.Groups["body"].Value).Select(m => m.Groups[1].Value)).Distinct();
    properties.Should().OnlyContain(p => p == "transform" || p == "opacity" || p == "animation-timing-function");
  }

  [Fact]
  public void WalkEveryLegAndSwingTheRobe()
  {
    foreach (var part in new[] { ".leg", ".shin", ".rider", ".robe", ".arm" })
      Regex.IsMatch(Css, $@"{Regex.Escape(part)}[^{{]*\{{[^}}]*animation-name:\s*wise-men-", RegexOptions.Singleline)
        .Should().BeTrue($"{part} has its own part of the walk");
  }

  [Fact]
  public void StandStillUnderReducedMotion()
  {
    var reduced = Css[Css.IndexOf("@media (prefers-reduced-motion: reduce)", StringComparison.Ordinal)..];

    reduced.Should().Contain(".procession").And.Contain(".king *").And.Contain("animation: none");
  }

  [Fact]
  public void PauseWhileThePageIsHidden()
  {
    Css.Should().MatchRegex(@":root\[data-page-hidden\][^{]*\{[^}]*animation-play-state:\s*paused");

    var script = File.ReadAllText(Path.Combine(Root(), "src", "Hoss.Ui", "wwwroot", "hoss-card-motion.js"));
    script.Should().Contain("visibilitychange").And.Contain("pageHidden", "the script marks the page while it is hidden");
  }

  [GeneratedRegex(@"@keyframes\s+[\w-]+\s*\{(?<body>(?:[^{}]*\{[^{}]*\})*)\s*\}")]
  private static partial Regex Keyframes();

  [GeneratedRegex(@"([\w-]+)\s*:")]
  private static partial Regex Property();

  private static string Root()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
