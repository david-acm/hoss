using System.Text;
using System.Text.RegularExpressions;
using MudBlazor;

namespace Hoss.Ui.Theme;

/// <summary>
/// A named theme: a <see cref="HossPalette"/> and the two things built from it, the
/// <see cref="MudTheme"/> for MudBlazor components and the <c>--hoss-*</c> CSS custom properties for
/// scoped CSS. Both are derived, so a <c>with</c> copy with another palette rebuilds them.
/// </summary>
public sealed partial record HossTheme(string Name, HossPalette Palette)
{
  private (HossPalette Palette, HossMotion Motion, MudTheme Mud, string Css)? _built;

  /// <summary>The name players see in the theme switch.</summary>
  public string Title { get; init; } = Name;

  /// <summary>How this theme moves (durations and easings): <c>--hoss-motion-{kebab-name}</c> beside the palette's variables.</summary>
  public HossMotion Motion { get; init; } = HossMotion.Calm;

  /// <summary>How many times its designed durations this theme's event motion takes (<see cref="MotionPace"/>).</summary>
  public double Pace { get; init; } = 1;

  public MudTheme MudTheme => Built().Mud;

  /// <summary>How this theme dresses for Christmas (<see cref="SeasonCalendar"/>); null: it doesn't.</summary>
  public ChristmasPalette? Christmas { get; init; }

  /// <summary>
  /// Declarations for a <c>:root</c> rule laid over <see cref="CssVariables"/> while a season is on: the season's own
  /// tokens as <c>--hoss-xmas-{kebab-name}</c>, and the theme tokens it replaces (the card backs). Empty out of season.
  /// </summary>
  public string SeasonCss(Season season) => season == Season.Christmas && Christmas is { } xmas
    ? $"{BuildCss("--hoss-xmas-", xmas)} --hoss-card-back: var(--hoss-xmas-card-back);"
    : "";

  /// <summary>The look cascaded to the page's decorations for <paramref name="season"/>; null when there is none.</summary>
  public SeasonLook? LookFor(Season season) =>
    season == Season.Christmas && Christmas is { } xmas ? new SeasonLook(season, xmas.Style) : null;

  /// <summary>A large desktop (1920×1080): the chrome (seat badges, score, side panel, status) is zoomed up.</summary>
  public const string LargeDesktop = "(min-width: 1600px) and (min-height: 1000px)";

  /// <summary>How much the chrome is zoomed on a <see cref="LargeDesktop"/>, as <c>--hoss-zoom</c> (1 elsewhere).</summary>
  public const string LargeZoom = "1.2";

  /// <summary>A tablet held upright (iPad mini to iPad Pro 13): the phone's table, scaled up (Game.razor.css).</summary>
  public const string TabletUpright = "(min-width: 700px) and (min-height: 900px) and (orientation: portrait)";

  /// <summary>How much the chrome is zoomed on a <see cref="TabletUpright"/>, as <c>--hoss-zoom</c>.</summary>
  public const string TabletZoom = "1.3";

  /// <summary>
  /// A large tablet held upright (iPad Pro 12.9 and 13, 1024 and 1032 wide): its pages (landing, lobby, hand summary,
  /// game won) are zoomed further than a smaller tablet's, so they take the same share of the wider screen.
  /// </summary>
  public const string LargeTabletUpright = TabletUpright + " and (min-width: 960px)";

  /// <summary>
  /// How much a page's whole column (landing, lobby, hand summary, game won) is zoomed on a <see cref="TabletUpright"/>,
  /// as <c>--hoss-page-zoom</c> (1 elsewhere): the phone's page, scaled up as the table is.
  /// </summary>
  public const string TabletPageZoom = "1.3";

  /// <summary>How much a page's column is zoomed on a <see cref="LargeTabletUpright"/>, as <c>--hoss-page-zoom</c>.</summary>
  public const string LargeTabletPageZoom = "1.55";

  /// <summary>Declarations for a <c>:root</c> rule, one <c>--hoss-{kebab-name}: value;</c> per token.</summary>
  public string CssVariables => Built().Css;

  /// <summary>
  /// Only the named variables of <see cref="CssVariables"/> (e.g. <c>--hoss-banner</c>), as declarations: what a page
  /// needs before the theme paints (Layout/ErrorCard). An unknown name is left out.
  /// </summary>
  public string Declarations(IEnumerable<string> names)
  {
    var all = CssVariables.Split("; ", StringSplitOptions.RemoveEmptyEntries)
      .Select(d => d.TrimEnd(';').Split(": ", 2))
      .ToDictionary(p => p[0], p => p[1]);
    return string.Join(" ", names.Where(all.ContainsKey).Select(n => $"{n}: {all[n]};"));
  }

  private (HossPalette Palette, HossMotion Motion, MudTheme Mud, string Css) Built()
  {
    if (_built is not { } built || !ReferenceEquals(built.Palette, Palette) || !ReferenceEquals(built.Motion, Motion))
      _built = built = (Palette, Motion, BuildMudTheme(Palette), $"{BuildCss("--hoss-", Palette)} {BuildCss("--hoss-motion-", Motion)}");
    return built;
  }

  // MudThemeProvider renders PaletteLight by default; the palette itself decides light or dark.
  // Both palettes come from the same tokens, so an OS light/dark switch never repaints the game.
  private static MudTheme BuildMudTheme(HossPalette p) => new()
  {
    PaletteLight = Fill(new PaletteLight(), p),
    PaletteDark = Fill(new PaletteDark(), p),
    Typography = new Typography
    {
      Default = new DefaultTypography { FontFamily = Stack(p.Font) },
      H1 = new H1Typography { FontFamily = Stack(p.FontDisplay) },
      H2 = new H2Typography { FontFamily = Stack(p.FontDisplay) },
      H3 = new H3Typography { FontFamily = Stack(p.FontDisplay) },
      H4 = new H4Typography { FontFamily = Stack(p.FontDisplay) },
      H5 = new H5Typography { FontFamily = Stack(p.FontDisplay) },
      H6 = new H6Typography { FontFamily = Stack(p.FontDisplay) },
      Button = new ButtonTypography { FontFamily = Stack(p.FontDisplay), LetterSpacing = ".07em", FontWeight = "400" },
    },
    LayoutProperties = new LayoutProperties { DefaultBorderRadius = p.Radius },
  };

  // MudBlazor quotes every family with a space itself, so the stack goes over unquoted ('Alfa Slab One'
  // would become ''Alfa Slab One'', an invalid value that silently dropped buttons to the body face).
  private static string[] Stack(string fonts) =>
    [.. fonts.Split(',', StringSplitOptions.TrimEntries).Select(f => f.Trim('\'', '"'))];

  private static T Fill<T>(T palette, HossPalette p) where T : Palette
  {
    palette.Primary = p.Primary;
    palette.PrimaryContrastText = p.PrimaryContrast;
    palette.Secondary = p.Secondary;
    palette.SecondaryContrastText = p.SecondaryContrast;
    palette.Success = p.Success;
    palette.Error = p.Error;
    palette.Background = p.Background;
    palette.Surface = p.Surface;
    palette.AppbarBackground = p.AppBar;
    palette.AppbarText = p.AppBarText;
    palette.TextPrimary = p.Text;
    palette.TextSecondary = p.TextMuted;
    palette.TextDisabled = p.TextDisabled;
    palette.ActionDefault = p.TextMuted;
    palette.ActionDisabled = p.ActionDisabled;
    palette.ActionDisabledBackground = p.ActionDisabledBackground;
    palette.LinesDefault = p.Lines;
    palette.LinesInputs = p.TextMuted;
    palette.TableLines = p.Lines;
    palette.Divider = p.Lines;
    palette.DrawerBackground = p.Surface;
    palette.DrawerText = p.Text;
    return palette;
  }

  private static string BuildCss<T>(string prefix, T tokens)
  {
    var css = new StringBuilder();
    foreach (var token in typeof(T).GetProperties().Where(t => t.PropertyType == typeof(string)))
      css.Append(prefix).Append(Kebab().Replace(token.Name, "-$1").ToLowerInvariant())
        .Append(": ").Append(token.GetValue(tokens)).Append("; ");
    return css.ToString().TrimEnd();
  }

  [GeneratedRegex("(?<!^)([A-Z])")]
  private static partial Regex Kebab();
}
