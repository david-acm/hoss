using MudBlazor;

namespace Hoss.Ui.Layout;

/// <summary>
/// HotDice's dark palette with its yellow primary, plus card-table accents: a red secondary (hearts and
/// diamonds) and a felt green for the table. Dark contrast text keeps filled yellow buttons legible.
/// </summary>
public static class HossTheme
{
  public const string Felt = "#0E3B2E";

  public static MudTheme Theme { get; } = new()
  {
    PaletteLight = new PaletteLight
    {
      Primary = "#FFE600",
      PrimaryContrastText = "#0A0A1A",
      PrimaryDarken = "#CCB800",
      PrimaryLighten = "#FFF280",
      Secondary = "#FF4D5E",
      SecondaryContrastText = "#0A0A1A",
      Background = "#0A0A1A",
      Surface = "#111128",
      AppbarBackground = "#050510",
      AppbarText = "#FFFFFF",
      TextPrimary = "#E8E8FF",
      TextSecondary = "#8888BB",
      TableLines = "#222244",
      Divider = "#222244",
      LinesInputs = "#8888BB",
      ActionDisabledBackground = "#2A2A45",
      ActionDisabled = "#9A9AC8",
      ActionDefault = "#C8C8E8",
      TextDisabled = "#6E6E95",
    },
  };
}
