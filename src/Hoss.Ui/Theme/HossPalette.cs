namespace Hoss.Ui.Theme;

/// <summary>
/// Every visual token the UI uses: colours (#RRGGBB, or #RRGGBBAA for translucent fills), the font stack,
/// corner radii and shadows. Components never hard-code these. Each token reaches the page twice: through
/// the MudTheme built from it and as a CSS custom property, <c>--hoss-{kebab-name}</c>, for scoped CSS.
/// </summary>
public sealed record HossPalette
{
  // Brand and actions
  public required string Primary { get; init; }
  public required string PrimaryContrast { get; init; }
  public required string Secondary { get; init; }
  public required string SecondaryContrast { get; init; }
  public required string Success { get; init; }
  public required string Error { get; init; }

  // Surfaces and text
  public required string Background { get; init; }
  public required string Surface { get; init; }
  public required string AppBar { get; init; }
  public required string AppBarText { get; init; }
  public required string Text { get; init; }
  public required string TextMuted { get; init; }
  public required string TextDisabled { get; init; }
  public required string Lines { get; init; }
  public required string ActionDisabled { get; init; }
  public required string ActionDisabledBackground { get; init; }

  // The card table
  public required string Table { get; init; }
  public required string Seat { get; init; }
  public required string SeatMine { get; init; }

  // Type, shape, depth
  public required string Font { get; init; }
  public required string Radius { get; init; }
  public required string RadiusLarge { get; init; }
  public required string TableShadow { get; init; }
}
