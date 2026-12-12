namespace Hoss.Ui.Theme;

/// <summary>
/// The registry of themes; the first is the default. Add a theme by adding a palette here
/// (docs/decisions/0002-ui-themes.md). Every pair that carries text is checked at WCAG AA by ThemeShould.
/// </summary>
public static class HossThemes
{
  // Wood grain (stretched fractal noise) and felt nap, as inline SVG noise: drawn, not image files.
  private const string Grain = "url(\"data:image/svg+xml,%3Csvg%20xmlns%3D%27http%3A%2F%2Fwww.w3.org%2F2000%2Fsvg%27%20width%3D%27600%27%20height%3D%27600%27%3E%3Cfilter%20id%3D%27g%27%20x%3D%270%27%20y%3D%270%27%20width%3D%271%27%20height%3D%271%27%3E%3CfeTurbulence%20type%3D%27fractalNoise%27%20stitchTiles%3D%27stitch%27%20baseFrequency%3D%270.004%200.09%27%20numOctaves%3D%274%27%20seed%3D%277%27%2F%3E%3CfeColorMatrix%20values%3D%270%200%200%200%200.10%20%200%200%200%200%200.05%20%200%200%200%200%200.02%20%201.6%200%200%200%20-0.62%27%2F%3E%3C%2Ffilter%3E%3Crect%20width%3D%27600%27%20height%3D%27600%27%20filter%3D%27url%28%23g%29%27%2F%3E%3C%2Fsvg%3E\")";
  private const string Nap = "url(\"data:image/svg+xml,%3Csvg%20xmlns%3D%27http%3A%2F%2Fwww.w3.org%2F2000%2Fsvg%27%20width%3D%27160%27%20height%3D%27160%27%3E%3Cfilter%20id%3D%27f%27%20x%3D%270%27%20y%3D%270%27%20width%3D%271%27%20height%3D%271%27%3E%3CfeTurbulence%20type%3D%27fractalNoise%27%20stitchTiles%3D%27stitch%27%20baseFrequency%3D%270.9%27%20numOctaves%3D%272%27%20seed%3D%273%27%2F%3E%3CfeColorMatrix%20values%3D%270%200%200%200%200%20%200%200%200%200%200%20%200%200%200%200%200%20%200%200%200%200.16%200%27%2F%3E%3C%2Ffilter%3E%3Crect%20width%3D%27160%27%20height%3D%27160%27%20filter%3D%27url%28%23f%29%27%2F%3E%3C%2Fsvg%3E\")";
  private const string Planks = "repeating-linear-gradient(180deg, transparent 0 166px, #00000061 166px 168px, #FFE2B412 168px 169px), linear-gradient(100deg, #FFD6A012, #00000024 60%, #FFD6A00A)";
  private const string Zilla = "'Zilla Slab', Georgia, serif";

  /// <summary>
  /// "Wooden table" (the default): a walnut table with a green felt inset, ivory cards, brass accents and
  /// sign-painter lettering (Alfa Slab One for display, Zilla Slab for everything else).
  /// </summary>
  public static HossTheme Wood { get; } = new("wood", new HossPalette
  {
    Primary = "#D9B36A",
    PrimaryContrast = "#24160D",
    Secondary = "#EE9C7E",
    SecondaryContrast = "#24160D",
    Success = "#9AD4A6",
    Error = "#FFA393",
    Raised = "#4A3020",
    Track = "#957452",
    Background = "#3A2416",
    Page = $"{Grain}, {Planks}, #3A2416",
    Surface = "#24160D",
    AppBar = "#24160D",
    AppBarText = "#F6EEDC",
    Text = "#F6EEDC",
    TextMuted = "#D2BF9F",
    TextDisabled = "#9C8768",
    Lines = "#6E4D31",
    ActionDisabled = "#9C8768",
    ActionDisabledBackground = "#4A3020",
    Scrim = "#1A0F089E",
    Table = $"radial-gradient(ellipse at 50% 38%, #FFFFFF1A, transparent 68%), {Nap}, #1F4D3A",
    TableBase = "#1F4D3A",
    TableRim = "#6E4D31",
    TableShadow = "inset 0 0 0 3px #B08A4A, inset 0 0 0 5px #24160D, inset 0 8px 26px #0000008C",
    Seat = "#24160D",
    SeatMine = "#D9B36A",
    TeamUs = "#9CCBEB",
    TeamThem = "#F2AE6B",
    CardFace = "#FBF6E9",
    CardEdge = "#D8CBAE",
    CardShadow = "0 1px 2px #0000004D, 0 6px 14px #00000052",
    CardBack = "repeating-linear-gradient(45deg, #7A2E1F 0 4px, #5A1F14 4px 8px)",
    CardBackEdge = "#D9B36A",
    SuitBlack = "#1A1A1A",
    SuitRed = "#B3121F",
    Ring = "0 0 0 3px #D9B36A, 0 10px 18px #00000073",
    Banner = "linear-gradient(180deg, #FBF4E2, #F0E2C2)",
    BannerBase = "#F0E2C2",
    BannerEdge = "#B08A4A",
    BannerShadow = "inset 0 0 0 5px #FBF4E2, inset 0 0 0 6px #C9A66A, 0 18px 40px #00000080",
    BannerText = "#2A1A10",
    BannerMuted = "#6B5236",
    Made = "#2F6B3B",
    Set = "#9E2A22",
    Sparkle = "#D9B36A",
    HeadlineGlow = "none",
    RingDiscard = "0 0 0 3px #EE9C7E, 0 10px 18px #00000073",
    Font = Zilla,
    FontDisplay = "'Alfa Slab One', " + Zilla,
    FontLabel = Zilla,
    FontRank = Zilla,
    RankWeight = "700",
    LabelScale = "1",
    DisplayScale = "1",
    DisplayMin = "14px",
    Radius = "10px",
    RadiusLarge = "18px",
    RadiusCard = "8px",
    RadiusPill = "999px",
    Clear = "transparent",
    MotionCardPlay = "420ms",
    MotionCardStagger = "240ms",
    MotionCardEase = "cubic-bezier(.2, .75, .3, 1)",
    MotionCardLand = "none",
    MotionCardFade = "140ms",
    MotionTrickHold = "700ms",
    MotionTrickCollect = "440ms",
    MotionTrickTick = "360ms",
    MotionHandClose = "280ms",
  })
  { Title = "Wooden table", Motion = HossMotion.Calm };

  /// <summary>
  /// "Neon": synthwave CRT night (the HotDice family) — indigo, electric yellow, hot pink and cyan glow,
  /// Press Start 2P for display, VT323 for labels, Inter for body text and card ranks.
  /// </summary>
  public static HossTheme Neon { get; } = new("neon", new HossPalette
  {
    Primary = "#FFE600",
    PrimaryContrast = "#0A0A1A",
    Secondary = "#FF2D6B",
    SecondaryContrast = "#0A0A1A",
    Success = "#39FF88",
    Error = "#FF5C7A",
    Raised = "#16163A",
    Track = "#6A6AA0",
    Background = "#0A0A1A",
    Page = "#0A0A1A",
    Surface = "#16163A",
    AppBar = "#16163A",
    AppBarText = "#E8E8FF",
    Text = "#E8E8FF",
    TextMuted = "#9A9AC8",
    TextDisabled = "#5A5A88",
    Lines = "#34346E",
    ActionDisabled = "#6A6A98",
    ActionDisabledBackground = "#1E1E44",
    Scrim = "#0A0A1AB3",
    Table = "linear-gradient(#FF2D6B22 1px, transparent 1px) 0 0 / 26px 26px, linear-gradient(90deg, #FF2D6B22 1px, transparent 1px) 0 0 / 26px 26px, #0E0E26",
    TableBase = "#0E0E26",
    TableRim = "#34346E",
    TableShadow = "inset 0 0 24px #FF2D6B33",
    Seat = "#16163A",
    SeatMine = "#FFE600",
    TeamUs = "#00E5FF",
    TeamThem = "#FF5EC8",
    CardFace = "#F4F1FF",
    CardEdge = "#C9C3F0",
    CardShadow = "0 3px 0 #00000059",
    CardBack = "repeating-linear-gradient(45deg, #2A1060 0 4px, #16163A 4px 8px)",
    CardBackEdge = "#FF2D6B",
    SuitBlack = "#14142B",
    SuitRed = "#D0103A",
    Ring = "0 0 0 3px #FFE600, 0 0 14px #FFE600",
    Banner = "#16163A",
    BannerBase = "#16163A",
    BannerEdge = "#FF2D6B",
    BannerShadow = "0 0 34px #FF2D6B66",
    BannerText = "#E8E8FF",
    BannerMuted = "#9A9AC8",
    Made = "#39FF88",
    Set = "#FF5C7A",
    Sparkle = "#FFE600",
    HeadlineGlow = "0 0 12px currentColor, 0 0 30px currentColor",
    RingDiscard = "0 0 0 3px #FF2D6B, 0 0 14px #FF2D6B",
    Font = "Inter, system-ui, sans-serif",
    FontDisplay = "'Press Start 2P', monospace",
    FontLabel = "VT323, monospace",
    FontRank = "Inter, system-ui, sans-serif",
    RankWeight = "800",
    LabelScale = "1.3",
    DisplayScale = "0.62",
    DisplayMin = "14px",
    Radius = "8px",
    RadiusLarge = "16px",
    RadiusCard = "7px",
    RadiusPill = "999px",
    Clear = "transparent",
    MotionCardPlay = "300ms",
    MotionCardStagger = "170ms",
    MotionCardEase = "cubic-bezier(.25, .9, .25, 1.06)",
    MotionCardLand = "brightness(1.35) drop-shadow(0 0 6px #FF2D6B)",
    MotionCardFade = "110ms",
    MotionTrickHold = "650ms",
    MotionTrickCollect = "340ms",
    MotionTrickTick = "240ms",
    MotionHandClose = "200ms",
  })
  { Title = "Neon", Motion = HossMotion.Snappy };

  public static HossTheme Default => Wood;

  public static IReadOnlyList<HossTheme> All { get; } = [Wood, Neon];
}
