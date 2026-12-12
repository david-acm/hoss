namespace Hoss.Ui.Theme;

/// <summary>
/// The registry of themes; the first is the default. Add a theme by adding a palette here.
/// </summary>
public static class HossThemes
{
  /// <summary>
  /// A neutral placeholder: dark greys and one muted accent, until the arcade palette is decided
  /// (docs/decisions/0001-ui-stack.md).
  /// </summary>
  public static HossTheme Default { get; } = new("default", new HossPalette
  {
    Primary = "#A8C7FA",
    PrimaryContrast = "#0B1D36",
    Secondary = "#D0D0D0",
    SecondaryContrast = "#1A1A1A",
    Success = "#81C995",
    Error = "#F28B82",
    Background = "#121212",
    Surface = "#1E1E1E",
    AppBar = "#1A1A1A",
    AppBarText = "#EDEDED",
    Text = "#EDEDED",
    TextMuted = "#A8A8A8",
    TextDisabled = "#6B6B6B",
    Lines = "#3A3A3A",
    ActionDisabled = "#8A8A8A",
    ActionDisabledBackground = "#2C2C2C",
    Table = "#1A211D",
    Seat = "#FFFFFF0A",
    SeatMine = "#A8C7FA",
    Font = "Roboto, Helvetica, Arial, sans-serif",
    Radius = "8px",
    RadiusLarge = "16px",
    TableShadow = "inset 0 0 0 2px #3A3A3A",
    Raised = "#2C2C2C",
    Page = "#121212",
    Scrim = "#000000A0",
    TableBase = "#1A211D",
    TableRim = "#3A3A3A",
    TeamUs = "#A8C7FA",
    TeamThem = "#F2AE6B",
    CardFace = "#FFFFFF",
    CardEdge = "#D0D0D0",
    CardShadow = "none",
    CardBack = "#3A3A3A",
    CardBackEdge = "#A8C7FA",
    SuitBlack = "#111111",
    SuitRed = "#C8102E",
    Ring = "0 0 0 3px #A8C7FA",
    FontDisplay = "Roboto, sans-serif",
    FontLabel = "Roboto, sans-serif",
    FontRank = "Roboto, sans-serif",
    RankWeight = "700",
    LabelScale = "1",
    DisplayScale = "1",
    RadiusCard = "8px",
  });

  public static HossTheme Wood => Default;

  public static HossTheme Neon => Default;

  public static IReadOnlyList<HossTheme> All { get; } = [Default];
}
