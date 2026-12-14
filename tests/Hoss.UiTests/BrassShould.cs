using System.Text.RegularExpressions;

namespace Hoss.UiTests;

/// <summary>
/// Polished brass (design A) is worn in a few key places only: the live main buttons and the landing tiles take the
/// brass face and bevel, the felt a brass frame, the desktop sign brass lettering, and the seat whose turn it is the
/// ring's own colour. Each through a <c>--hoss-*</c> token, so neon (whose brass is its flat yellow) is unchanged.
/// </summary>
public sealed partial class BrassShould
{
  [Fact]
  public void FaceTheLiveMainButtonInBrassAndRingItAcrossAGap()
  {
    var rule = Rule("src/Hoss.Ui/Pages/Game.razor.css", ".actions .main:not(:disabled):not(.swap)");

    rule.Should().Contain("background: var(--hoss-brass-face)")
      .And.Contain("border-color: var(--hoss-brass-edge)")
      .And.Contain("box-shadow: var(--hoss-brass-bevel), var(--hoss-ring-live)");
  }

  [Theory]
  [InlineData("src/Hoss.Ui/Pages/Home.razor.css", ".tile.filled")]
  [InlineData("src/Hoss.Ui/Components/HandSummaryModal/HandSummaryModal.razor.css", ".main:not(:disabled)")]
  [InlineData("src/Hoss.Ui/Components/GameWon/GameWon.razor.css", ".actions .main:not(:disabled)")]
  public void FaceTheOtherMainButtonsInBrass(string file, string selector)
  {
    var rule = Rule(file, selector);

    rule.Should().Contain("background: var(--hoss-brass-face)")
      .And.Contain("border-color: var(--hoss-brass-edge)")
      .And.Contain("box-shadow: var(--hoss-brass-bevel), var(--hoss-card-shadow)");
  }

  [Fact]
  public void FrameTheFeltInBrassWithoutCatchingATap()
  {
    var rule = Rule("src/Hoss.Ui/Pages/Game.razor.css", ".felt::after");

    rule.Should().Contain("background: var(--hoss-table-frame)").And.Contain("pointer-events: none");
  }

  [Fact]
  public void LetterTheDesktopSignInBrass()
  {
    var rule = Rule("src/Hoss.Ui/Pages/Game.razor.css", ".top-logo");

    rule.Should().Contain("background: var(--hoss-brass-face)")
      .And.Contain("background-clip: text")
      .And.Contain("color: var(--hoss-clear)")
      .And.Contain("border-top: 3px double var(--hoss-brass-ink)");
  }

  [Theory]
  [InlineData("src/Hoss.Ui/Components/SeatBadge/SeatBadge.razor.css", ".seat-badge.turn")]
  [InlineData("src/Hoss.Ui/Components/StatusLine/StatusLine.razor.css", ".me.turn")]
  public void BorderTheTurnInTheRingsOwnColour(string file, string selector)
  {
    Rule(file, selector).Should().Contain("border-color: var(--hoss-ring-colour)");
  }

  /// <summary>The bodies of every rule (at any breakpoint) whose selector list is exactly <paramref name="selector"/>.</summary>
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
