using System.Globalization;
using System.Text.RegularExpressions;
using Hoss.Ui.Theme;

namespace Hoss.UiTests;

/// <summary>
/// Motion is a theme token like colour: every duration and easing comes from <see cref="HossMotion"/> as a
/// <c>--hoss-motion-*</c> variable (wood calm and weighty, neon snappier), and every animation has a
/// reduced-motion version.
/// </summary>
public sealed partial class MotionStylesShould
{
  public static TheoryData<string> Themes() => [.. HossThemes.All.Select(t => t.Name)];

  [Theory]
  [MemberData(nameof(Themes))]
  public void EmitAMotionVariableForEveryToken(string name)
  {
    var theme = HossThemes.All.Single(t => t.Name == name);

    foreach (var token in typeof(HossMotion).GetProperties().Where(p => p.PropertyType == typeof(string)))
    {
      var variable = "--hoss-motion-" + Regex.Replace(token.Name, "(?<!^)([A-Z])", "-$1").ToLowerInvariant();
      theme.CssVariables.Should().Contain($"{variable}: {token.GetValue(theme.Motion)};");
    }
  }

  [Fact]
  public void MoveNeonSnappierThanWood()
  {
    foreach (var token in Durations())
      Ms(token.GetValue(HossThemes.Neon.Motion)).Should().BeLessThanOrEqualTo(Ms(token.GetValue(HossThemes.Wood.Motion)), token.Name);
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepACardMoveQuickAndTheWholeDealWellUnderASecondAndAHalf(string name)
  {
    var motion = HossThemes.All.Single(t => t.Name == name).Motion;

    Ms(motion.Move).Should().BeInRange(250, 480);
    Ms(motion.Deal).Should().BeInRange(200, 450);
    // 24 cards, one round at a time: the last leaves 23 steps after the first and lands a flight later.
    (23 * Ms(motion.DealStep) + Ms(motion.Deal)).Should().BeLessThan(1650);
  }

  [Fact]
  public void GiveEveryAnimationAReducedMotionVersion()
  {
    var offences = StyleSheets()
      .Where(f => Animates().IsMatch(File.ReadAllText(f)) && !File.ReadAllText(f).Contains("prefers-reduced-motion: reduce"))
      .Select(f => Path.GetRelativePath(RepositoryRoot(), f));

    offences.Should().BeEmpty();
  }

  /// <summary>The trump watermark's one-time reveal (scale and fade) is a plain fade with reduced motion.</summary>
  [Fact]
  public void RevealTheTrumpWithAPlainFadeUnderReducedMotion()
  {
    var css = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Hoss.Ui", "Components", "TrumpMark", "TrumpMark.razor.css"));
    var reduced = css[css.IndexOf("prefers-reduced-motion: reduce", StringComparison.Ordinal)..];

    css.Should().Contain("[data-reveal]").And.Contain("scale");
    reduced.Should().Contain("[data-reveal]").And.Contain("trump-mark-fade");
    reduced.Should().NotContain("scale");
  }

  /// <summary>The next deal fades the hand summary out (opacity only), the same plain fade with reduced motion.</summary>
  [Fact]
  public void FadeTheHandSummaryOutPlainly()
  {
    var css = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Hoss.Ui", "Components", "HandSummaryModal", "HandSummaryModal.razor.css"));
    var reduced = css[css.IndexOf("prefers-reduced-motion: reduce", StringComparison.Ordinal)..];
    var leave = css[css.IndexOf("@keyframes scrim-out", StringComparison.Ordinal)..];

    css.Should().Contain(".modal-scrim[data-leave]");
    leave[..leave.IndexOf('}')].Should().Contain("opacity").And.NotContain("transform");
    reduced.Should().Contain(".modal-scrim[data-leave]").And.Contain("scrim-out");
  }

  [Fact]
  public void TakeEveryDurationAndDelayFromTheMotionTokens()
  {
    var offences = StyleSheets()
      .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: Path.GetRelativePath(RepositoryRoot(), f), Line: i + 1, Text: line)))
      .Where(l => LiteralTime().IsMatch(l.Text))
      .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}");

    offences.Should().BeEmpty();
  }

  private static IEnumerable<System.Reflection.PropertyInfo> Durations() =>
    typeof(HossMotion).GetProperties().Where(p => p.PropertyType == typeof(string) && Ms(p.GetValue(HossThemes.Wood.Motion)) >= 0);

  /// <summary>"340ms" → 340, "1.2s" → 1200; −1 for a token that is not a duration (an easing).</summary>
  private static double Ms(object? value) => value is string s && Duration().Match(s) is { Success: true } m
    ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * (m.Groups[2].Value == "s" ? 1000 : 1)
    : -1;

  [GeneratedRegex(@"^(\d+(?:\.\d+)?)(ms|s)$")]
  private static partial Regex Duration();

  [GeneratedRegex(@"(?<![\w-])(?:animation|transition)(?:-name|-duration)?\s*:")]
  private static partial Regex Animates();

  // A time written into an animation or transition (its duration or delay) instead of a --hoss-motion-* token.
  [GeneratedRegex(@"(?<![\w-])(?:animation|transition)[\w-]*\s*:[^;]*?(?<![\w.-])\.?\d+(?:\.\d+)?m?s\b")]
  private static partial Regex LiteralTime();

  private static IEnumerable<string> StyleSheets() =>
    Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "src", "Hoss.Ui"), "*.css", SearchOption.AllDirectories)
      .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
               && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
