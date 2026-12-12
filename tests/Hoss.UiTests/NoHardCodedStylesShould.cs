using System.Text.RegularExpressions;

namespace Hoss.UiTests;

/// <summary>
/// Every colour, font, radius and shadow comes from the theme (src/Hoss.Ui/Theme), so a theme can be
/// swapped without touching a component. Components and scoped CSS use <c>var(--hoss-*)</c> or MudBlazor
/// colours.
/// </summary>
public sealed partial class NoHardCodedStylesShould
{
  [Fact]
  public void LeaveColoursFontsRadiiAndShadowsToTheTheme()
  {
    var root = RepositoryRoot();
    var files = new[] { "src/Hoss.Ui", "src/Hoss.Web/Components" }
      .SelectMany(dir => Directory.EnumerateFiles(Path.Combine(root, dir), "*.*", SearchOption.AllDirectories))
      .Where(f => f.EndsWith(".razor") || f.EndsWith(".css") || f.EndsWith(".cs"))
      .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
               && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
               && !f.Contains($"src{Path.DirectorySeparatorChar}Hoss.Ui{Path.DirectorySeparatorChar}Theme{Path.DirectorySeparatorChar}"));

    var offences = files
      .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: Path.GetRelativePath(root, f), Line: i + 1, Text: line)))
      .Where(l => HardCoded().IsMatch(l.Text))
      .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}");

    offences.Should().BeEmpty();
  }

  [Fact]
  public void KeepClearOfMudBlazorsGlobalColourClasses()
  {
    // MudBlazor defines .black, .red, .white … as global background utilities: a scoped .playing-card.black
    // painted every spade black.
    var root = RepositoryRoot();
    var offences = Directory.EnumerateFiles(Path.Combine(root, "src/Hoss.Ui"), "*.css", SearchOption.AllDirectories)
      .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
               && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
      .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: Path.GetRelativePath(root, f), Line: i + 1, Text: line)))
      .Where(l => MaterialColourClass().IsMatch(l.Text))
      .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}");

    offences.Should().BeEmpty();
  }

  [GeneratedRegex(@"\.(?:black|white|red|pink|purple|indigo|blue|cyan|teal|green|lime|yellow|amber|orange|brown|grey|gray)(?![\w-])")]
  private static partial Regex MaterialColourClass();

  // A hex or rgb()/hsl() colour, or a colour, background, font, radius, outline or shadow declared with a
  // literal value instead of var(--hoss-*).
  [GeneratedRegex(@"#[0-9a-fA-F]{3,8}\b|\b(?:rgba?|hsla?)\(|(?<![\w-])(?:font-family|border-radius|box-shadow|outline|background|[\w-]*color)\s*:(?>\s*)(?!var\()", RegexOptions.IgnoreCase)]
  private static partial Regex HardCoded();

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
