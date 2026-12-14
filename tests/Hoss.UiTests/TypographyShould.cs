using System.Globalization;
using System.Text.RegularExpressions;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests;

/// <summary>
/// Type that stays readable in every theme: a pixel display face never drops below 14px, MudBlazor's
/// buttons get the display face, quiet tracks are visible, and a large desktop gets larger chrome.
/// </summary>
public sealed partial class TypographyShould : UiTest
{
  private const double Graphic = 3;   // WCAG 1.4.11 non-text contrast

  public static TheoryData<string> Themes() => [.. HossThemes.All.Select(t => t.Name)];

  [Theory]
  [MemberData(nameof(Themes))]
  public void NeverDrawDisplayTextBelowFourteenPixels(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;

    Pixels(p.DisplayMin).Should().BeGreaterThanOrEqualTo(14, "Press Start 2P is unreadable below 14px (docs/ux-research.md §3.6)");
  }

  /// <summary>Neon's display scale (0.62) took the score, the bid pad and the main buttons down to 8–11px.</summary>
  [Fact]
  public void FloorEveryDisplaySizeAtTheThemeMinimum()
  {
    var root = RepositoryRoot();
    var offences = Directory.EnumerateFiles(Path.Combine(root, "src", "Hoss.Ui"), "*.css", SearchOption.AllDirectories)
      .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
               && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
      .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: Path.GetRelativePath(root, f), Line: i + 1, Text: line)))
      .Where(l => l.Text.Contains("var(--hoss-display-scale)") && !Floored().IsMatch(l.Text))
      .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}");

    offences.Should().BeEmpty("every display size is max(var(--hoss-display-min), calc(… * var(--hoss-display-scale)))");
  }

  /// <summary>
  /// MudBlazor quotes each family itself, so a stack written with quotes became <c>''Alfa Slab One''</c>, an
  /// invalid value: MudButtons fell back to the body face (CREATE GAME, JOIN, I'M READY).
  /// </summary>
  [Theory]
  [MemberData(nameof(Themes))]
  public void GiveMudBlazorButtonsTheDisplayFace(string name)
  {
    Services.GetRequiredService<ThemeService>().Select(name);
    var display = HossThemes.All.Single(t => t.Name == name).Palette.FontDisplay.Split(',')[0].Trim();

    var markup = Render<HossThemeProvider>().Markup;

    markup.Should().NotContain("''", "a doubly quoted family is invalid CSS");
    markup.Should().Contain($"--mud-typography-button-family: {display},");
  }

  /// <summary>An empty track (a switch that is off, a score bar) on the panels it sits on (3:1).</summary>
  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepEmptyTracksVisible(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;

    Contrast(p.Track, p.Surface).Should().BeGreaterThanOrEqualTo(Graphic, $"a track on the surface in {name}");
    Contrast(p.Track, p.Background).Should().BeGreaterThanOrEqualTo(Graphic, $"a track on the page in {name}");
  }

  /// <summary>The grain is a 600px tile; unstitched noise left a hard seam every 600px across the planks.</summary>
  [Fact]
  public void TileTheWoodGrainWithoutSeams()
  {
    var page = Uri.UnescapeDataString(HossThemes.Wood.Palette.Page);

    Regex.Matches(page, "<feTurbulence[^>]*>").Should().NotBeEmpty()
      .And.OnlyContain(m => m.Value.Contains("stitchTiles='stitch'"));
  }

  /// <summary>Stitching tiles the filter region, which by default overhangs the tile by 10% on each side.</summary>
  [Fact]
  public void FilterTheWoodGrainOverExactlyOneTile()
  {
    var page = Uri.UnescapeDataString(HossThemes.Wood.Palette.Page);

    Regex.Matches(page, "<filter[^>]*>").Should().NotBeEmpty()
      .And.OnlyContain(m => m.Value.Contains("x='0' y='0' width='1' height='1'"));
  }

  [Fact]
  public void ScaleTheChromeUpOnALargeDesktop()
  {
    var style = Render<HossThemeProvider>().Find("style#hoss-theme").TextContent;

    style.Should().Contain("--hoss-zoom: 1;");
    style.Should().MatchRegex(@"@media \(min-width: 1600px\) and \(min-height: 1000px\) \{ :root \{ --hoss-zoom: 1\.\d+; \} \}");
  }

  [Fact]
  public void ScaleTheChromeUpOnATabletHeldUpright()
  {
    var style = Render<HossThemeProvider>().Find("style#hoss-theme").TextContent;

    style.Should().MatchRegex(@"@media \(min-width: 700px\) and \(min-height: 900px\) and \(orientation: portrait\) \{ :root \{ --hoss-zoom: 1\.\d+; \} \}");
  }

  [GeneratedRegex(@"max\(var\(--hoss-display-min\), calc\(\d+px \* var\(--hoss-display-scale\)\)\)")]
  private static partial Regex Floored();

  private static double Pixels(string size) =>
    size.EndsWith("px") ? double.Parse(size[..^2], CultureInfo.InvariantCulture) : throw new FormatException($"'{size}' is not in px");

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }

  private static double Contrast(string a, string b)
  {
    var (la, lb) = (Luminance(a), Luminance(b));
    return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
  }

  private static double Luminance(string hex)
  {
    double Channel(int i)
    {
      var c = int.Parse(hex.AsSpan(1 + 2 * i, 2), NumberStyles.HexNumber) / 255.0;
      return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    return 0.2126 * Channel(0) + 0.7152 * Channel(1) + 0.0722 * Channel(2);
  }
}
