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
  private (HossPalette Palette, MudTheme Mud, string Css)? _built;

  /// <summary>The name players see in the theme switch.</summary>
  public string Title { get; init; } = Name;

  public MudTheme MudTheme => Built().Mud;

  /// <summary>Declarations for a <c>:root</c> rule, one <c>--hoss-{kebab-name}: value;</c> per token.</summary>
  public string CssVariables => Built().Css;

  private (HossPalette Palette, MudTheme Mud, string Css) Built()
  {
    if (_built is not { } built || !ReferenceEquals(built.Palette, Palette))
      _built = built = (Palette, BuildMudTheme(Palette), BuildCss(Palette));
    return built;
  }

  // MudThemeProvider renders PaletteLight by default; the palette itself decides light or dark.
  private static MudTheme BuildMudTheme(HossPalette p) => new()
  {
    PaletteLight = new PaletteLight
    {
      Primary = p.Primary,
      PrimaryContrastText = p.PrimaryContrast,
      Secondary = p.Secondary,
      SecondaryContrastText = p.SecondaryContrast,
      Success = p.Success,
      Error = p.Error,
      Background = p.Background,
      Surface = p.Surface,
      AppbarBackground = p.AppBar,
      AppbarText = p.AppBarText,
      TextPrimary = p.Text,
      TextSecondary = p.TextMuted,
      TextDisabled = p.TextDisabled,
      ActionDefault = p.TextMuted,
      ActionDisabled = p.ActionDisabled,
      ActionDisabledBackground = p.ActionDisabledBackground,
      LinesDefault = p.Lines,
      LinesInputs = p.TextMuted,
      TableLines = p.Lines,
      Divider = p.Lines,
    },
    Typography = new Typography
    {
      Default = new DefaultTypography { FontFamily = p.Font.Split(',', StringSplitOptions.TrimEntries) },
    },
    LayoutProperties = new LayoutProperties { DefaultBorderRadius = p.Radius },
  };

  private static string BuildCss(HossPalette p)
  {
    var css = new StringBuilder();
    foreach (var token in typeof(HossPalette).GetProperties().Where(t => t.PropertyType == typeof(string)))
      css.Append("--hoss-").Append(Kebab().Replace(token.Name, "-$1").ToLowerInvariant())
        .Append(": ").Append(token.GetValue(p)).Append("; ");
    return css.ToString().TrimEnd();
  }

  [GeneratedRegex("(?<!^)([A-Z])")]
  private static partial Regex Kebab();
}
