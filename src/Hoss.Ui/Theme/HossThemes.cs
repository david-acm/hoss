namespace Hoss.Ui.Theme;

/// <summary>
/// The registry of themes; the first is the default. Add a theme by adding a palette here
/// (docs/decisions/0002-ui-themes.md). Every pair that carries text is checked at WCAG AA by ThemeShould. The motion
/// durations written here are the designed ones; each theme runs them at <see cref="MotionPace.Table"/> (1.2).
/// </summary>
public static class HossThemes
{
  // The walnut planks: a tile rendered by tools/textures/render.py (grain, pores, plank seams and staggered butt joints),
  // drawn at 720x672 CSS px from 1.5x pixels; under a satin finish (a soft pool of light where the table is lit, its
  // edges falling off into shade). The layers are fixed to the viewport (HossThemeProvider), so the light stays put.
  private const string Planks = "radial-gradient(ellipse 75% 60% at 50% 38%, #FFE2B414, #FFE2B400 70%), radial-gradient(ellipse 130% 105% at 50% 45%, #0000 55%, #00000059), url('/_content/Hoss.Ui/textures/walnut-planks.webp') 0 0 / 720px 672px";
  // The felt: a tile of wool nap (a fine fuzz with light and dark fibres, tools/textures/render.py) at 256 CSS px from 2x
  // pixels, lit from above the middle and shaded towards the rail.
  private const string Felt = "radial-gradient(ellipse 70% 62% at 50% 40%, #FFFFFF17, #FFFFFF00 72%), radial-gradient(ellipse 120% 115% at 50% 45%, #0000 58%, #00000047), url('/_content/Hoss.Ui/textures/felt.webp') 0 0 / 256px 256px";
  // Card stock: a paper tile (a fine tooth and a few fibres, tools/textures/render.py) at 128 CSS px from 2x pixels,
  // under a satin sheen that catches the light at the top left and falls off a little at the foot.
  private const string Stock = "linear-gradient(165deg, #FFFFFF73, #FFFFFF00 40%, #5A3A1A00 62%, #5A3A1A12), url('/_content/Hoss.Ui/textures/card-stock.webp') 0 0 / 128px 128px";
  private const string Zilla = "'Zilla Slab', Georgia, serif";
  private const string Emoji = "'Apple Color Emoji', 'Segoe UI Emoji', 'Noto Color Emoji', sans-serif";

  // A tiny six-armed snowflake, tiled over the card backs in the season like wrapping paper.
  private const string WoodFlakes = "url(\"data:image/svg+xml,%3Csvg%20xmlns%3D%27http%3A%2F%2Fwww.w3.org%2F2000%2Fsvg%27%20width%3D%2716%27%20height%3D%2716%27%3E%3Cpath%20d%3D%27M8.00%2011.40L8.00%204.60M5.06%209.70L10.94%206.30M5.06%206.30L10.94%209.70%27%20stroke%3D%27%23F4EBDD%27%20stroke-opacity%3D%27.55%27%20stroke-width%3D%271.1%27%20stroke-linecap%3D%27round%27%20fill%3D%27none%27%2F%3E%3C%2Fsvg%3E\") 0 0 / 16px 16px";
  private const string NeonFlakes = "url(\"data:image/svg+xml,%3Csvg%20xmlns%3D%27http%3A%2F%2Fwww.w3.org%2F2000%2Fsvg%27%20width%3D%2716%27%20height%3D%2716%27%3E%3Cpath%20d%3D%27M8.00%2011.40L8.00%204.60M5.06%209.70L10.94%206.30M5.06%206.30L10.94%209.70%27%20stroke%3D%27%237DF9FF%27%20stroke-opacity%3D%27.6%27%20stroke-width%3D%271.1%27%20stroke-linecap%3D%27round%27%20fill%3D%27none%27%2F%3E%3C%2Fsvg%3E\") 0 0 / 16px 16px";

  /// <summary>A ribbon tied round a face-down card like a present: a band down the middle and one across.</summary>
  private static string Ribbon(string colour) =>
    $"linear-gradient(90deg, #0000 41%, {colour} 41% 59%, #0000 59%), linear-gradient(0deg, #0000 43%, {colour} 43% 57%, #0000 57%)";

  /// <summary>
  /// Wood's Christmas, an old Pennsylvania town's: soft white snow with a cool shadow and a white highlight, snow resting on the Iron Marker with a sprig of holly,
  /// holly on the hand result, the card backs wrapped like presents (a gold ribbon over paper flecked with snow), a pine
  /// garland with warm lights on the felt, red felt Santa hats, the nativity carved in brown on the hand result and the
  /// wise men a faint gold silhouette behind the landing page.
  /// </summary>
  private static ChristmasPalette WoodChristmas { get; } = new()
  {
    Style = SeasonStyle.Folk,
    Snow = "#F7F3EA",
    SnowVolume = "drop-shadow(.5px 1px 0 #9DB0C4) drop-shadow(0 2px 2.5px #0D141F66)",
    SnowShine = "#FFFFFF",
    SnowOpacity = ".7",
    SnowCap = "#FBF8F1",
    SnowShade = "#C3CDD8",
    SnowDeep = "#8496AC",
    SnowCast = "drop-shadow(0 1px .5px #2A140873) drop-shadow(0 3px 3px #1A0C0459)",
    Holly = "#3D8A4A",
    HollyShade = "#1F5A2C",
    Berry = "#C9332A",
    Star = "#F0C866",
    Glow = "none",
    Wire = "#3A2610",
    Bulb1 = "#FFD27A",
    Bulb2 = "#F07A5A",
    Bulb3 = "#9AD4A6",
    Bulb4 = "#FFF1C9",
    CardBack = $"{Ribbon("#F0C866")}, {WoodFlakes}, repeating-linear-gradient(45deg, #7A2E1F 0 4px, #5A1F14 4px 8px)",
    Faded = "#F0C866",
    FadedOpacity = ".14",
    Carving = "#6B4A2A",
    TextGround = "radial-gradient(farthest-side, #3A2416 72%, #3A241600)",
    SnowHaze = "radial-gradient(ellipse 85% 70% at 50% 45%, #F7F3EA00 22%, #F7F3EAE6 100%)",
  };

  /// <summary>
  /// Neon's Christmas, an arcade's: neon-tube snowflakes with a white-hot core and a glow, a string of blinking lights over the marker, a glowing star on
  /// the hand result, the card backs wrapped like presents (a green ribbon over cyan flakes), a glowing pine tube with
  /// chasing lights on the felt, Santa hats in tubes, and the nativity and the wise men as thin cyan outlines.
  /// </summary>
  private static ChristmasPalette NeonChristmas { get; } = new()
  {
    Style = SeasonStyle.Arcade,
    Snow = "#7DF9FF",
    SnowVolume = "drop-shadow(0 0 1.5px #00E5FF) drop-shadow(0 0 5px #00E5FF8C)",
    SnowShine = "#F2FEFF",
    SnowOpacity = ".6",
    SnowCap = "#E8FDFF",
    SnowShade = "#7DF9FF",
    SnowDeep = "#00B8D4",
    SnowCast = "drop-shadow(0 0 1.5px #00E5FF) drop-shadow(0 1px 5px #00E5FF99)",
    Holly = "#39FF88",
    HollyShade = "#1FA85A",
    Berry = "#FF2D6B",
    Star = "#FFE600",
    Glow = "drop-shadow(0 0 2px currentColor) drop-shadow(0 0 5px currentColor)",
    Wire = "#0A0A1A",
    Bulb1 = "#FF2D6B",
    Bulb2 = "#39FF88",
    Bulb3 = "#00E5FF",
    Bulb4 = "#FFE600",
    CardBack = $"{Ribbon("#39FF88")}, {NeonFlakes}, repeating-linear-gradient(45deg, #2A1060 0 4px, #16163A 4px 8px)",
    Faded = "#7DF9FF",
    FadedOpacity = ".2",
    Carving = "#7DF9FF",
    TextGround = "radial-gradient(farthest-side, #0A0A1A 72%, #0A0A1A00)",
    SnowHaze = "radial-gradient(ellipse 85% 70% at 50% 45%, #7DF9FF00 22%, #7DF9FFB3 100%)",
  };

  /// <summary>
  /// "Wooden table" (the default): a walnut table with a green felt inset, ivory cards, polished brass (a highlight
  /// and a shade, on the logo, the felt's frame and the live buttons; the turn ring the brightest of it) and
  /// sign-painter lettering (Alfa Slab One for display, Zilla Slab for everything else).
  /// </summary>
  public static HossTheme Wood { get; } = new HossTheme("wood", new HossPalette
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
    Page = $"{Planks}, #3A2416",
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
    Table = $"{Felt}, #1F4D3A",
    TableBase = "#1F4D3A",
    TableRim = "#6E4D31",
    TableShadow = "inset 0 0 0 3px #B08A4A, inset 0 0 0 5px #24160D, inset 0 8px 26px #0000008C",
    // Polished brass round the felt, lit from the top left: a conic sweep, so each side and corner of the rail catches the
    // light as a curved rail would (a bright run along the top, glints at the top-left and right-hand corners, the foot
    // and the left side in shade), and under it the old diagonal sheen, broken up.
    TableFrame = "conic-gradient(from 0deg at 50% 50%, #E8BE62 0deg, #FFE6A0 30deg, #FFF3CC 42deg, #D4A548 58deg, #B8893C 95deg, #9C7536 135deg, #C99A42 168deg, #A8803A 196deg, #9C7536 228deg, #B8893C 262deg, #D4A548 292deg, #FFEDB8 316deg, #FFF6D6 324deg, #F0C866 336deg, #E8BE62 360deg)",
    Seat = "#24160D",
    SeatMine = "#D9B36A",
    TeamUs = "#9CCBEB",
    TeamThem = "#F2AE6B",
    FeltEdgeUs = "#86B4D2",
    FeltEdgeThem = "#D49A5E",
    CardFace = "#FBF6E9",
    CardStock = $"{Stock}, #FBF6E9",
    CardEdge = "#D8CBAE",
    CardShadow = "0 1px 2px #0000004D, 0 6px 14px #00000052",
    CardInkMuted = "#7A6A50",
    CardPassed = "#B8BBA8",
    CardBack = "repeating-linear-gradient(45deg, #7A2E1F 0 4px, #5A1F14 4px 8px)",
    CardBackEdge = "#D9B36A",
    SuitBlack = "#1A1A1A",
    SuitRed = "#B3121F",
    Ring = "0 0 0 3px #FFD45C, 0 0 14px #FFD45CA6, 0 10px 18px #00000073",
    RingColour = "#FFD45C",
    RingLive = "0 0 0 2px #24160D, 0 0 0 5px #FFD45C, 0 0 14px #FFD45CA6, 0 10px 18px #00000073",
    Brass = "#D4A548",
    BrassHi = "#FFEDB8",
    BrassLight = "#F0C866",
    BrassShade = "#CC9A3E",
    BrassLo = "#6E4A18",
    BrassInk = "#F2D27E",
    BrassEdge = "#A57A32",
    BrassOutline = "#3A2610",
    BrassFace = "linear-gradient(180deg, #FFE7A6 0%, #EAC46C 46%, #D2A44A 54%, #E0B962 100%)",
    BrassBevel = "inset 0 1px 0 #FFF6D6, inset 0 -2px 0 #A57A32",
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
    RingUs = "0 0 0 3px #9CCBEB, 0 0 16px #9CCBEBB3, 0 10px 18px #00000073",
    RingThem = "0 0 0 3px #F2AE6B, 0 0 16px #F2AE6BB3, 0 10px 18px #00000073",
    TrumpMarkRed = "#7A0C1680",
    TrumpMarkBlack = "#1A1A1A5C",
    TrumpMarkFill = "currentColor",
    TrumpMarkLine = "0",
    TrumpMarkGlow = "none",
    TrumpBand = "#D9B36A",
    TrumpBandEdge = "#7A5A22",
    TrumpBandSize = "0.12",
    TrumpBandGlow = "none",
    LogoRim = "#D4A548",
    LogoRimHi = "#FFEDB8",
    LogoRimLo = "#9C7536",
    LogoField = "#1E3A5F",
    LogoGlow = "none",
    LogoTitleSize = "60px",
    LogoLineSize = "15.5px",
    LogoLineSpacing = "2.4px",
    ReactionTilt = "-3deg",
    ReactionEmojiSize = "1.15em",
    MotionReactionIn = "380ms",
    MotionReactionOut = "340ms",
    MotionReactionEase = "cubic-bezier(.3, 1.35, .6, 1)",
    Font = Zilla,
    FontDisplay = "'Alfa Slab One', " + Zilla,
    FontLabel = Zilla,
    FontRank = Zilla,
    FontEmoji = Emoji,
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
  { Title = "Wooden table", Motion = HossMotion.Calm, Christmas = WoodChristmas }.Paced(MotionPace.Table);

  /// <summary>
  /// "Neon": synthwave CRT night (the HotDice family) — indigo, electric yellow, hot pink and cyan glow,
  /// Press Start 2P for display, VT323 for labels, Inter for body text and card ranks.
  /// </summary>
  public static HossTheme Neon { get; } = new HossTheme("neon", new HossPalette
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
    TableFrame = "none",
    Seat = "#16163A",
    SeatMine = "#FFE600",
    TeamUs = "#00E5FF",
    TeamThem = "#FF5EC8",
    FeltEdgeUs = "#1A7C8C",
    FeltEdgeThem = "#A8468C",
    CardFace = "#F4F1FF",
    CardStock = "#F4F1FF",
    CardEdge = "#C9C3F0",
    CardShadow = "0 3px 0 #00000059",
    CardInkMuted = "#5B5588",
    CardPassed = "#B3AED6",
    CardBack = "repeating-linear-gradient(45deg, #2A1060 0 4px, #16163A 4px 8px)",
    CardBackEdge = "#FF2D6B",
    SuitBlack = "#14142B",
    SuitRed = "#D0103A",
    Ring = "0 0 0 3px #FFE600, 0 0 14px #FFE600",
    RingColour = "#FFE600",
    RingLive = "0 0 0 3px #FFE600, 0 0 14px #FFE600",
    Brass = "#FFE600",
    BrassHi = "#FFE600",
    BrassLight = "#FFE600",
    BrassShade = "#FFE600",
    BrassLo = "#FFE600",
    BrassInk = "#FFE600",
    BrassEdge = "#FFE600",
    BrassOutline = "none",
    BrassFace = "#FFE600",
    BrassBevel = "0 0 #0000",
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
    RingUs = "0 0 0 3px #00E5FF, 0 0 16px #00E5FF",
    RingThem = "0 0 0 3px #FF5EC8, 0 0 16px #FF5EC8",
    TrumpMarkRed = "#D0103A66",
    TrumpMarkBlack = "#E8E8FF26",
    TrumpMarkFill = "none",
    TrumpMarkLine = "1",
    TrumpMarkGlow = "drop-shadow(0 0 5px currentColor)",
    TrumpBand = "#FFE600",
    TrumpBandEdge = "#6B5E00",
    TrumpBandSize = "0.08",
    TrumpBandGlow = "0 0 8px #FFE600",
    LogoRim = "#FF2D6B",
    LogoRimHi = "#FF2D6B",
    LogoRimLo = "#FF2D6B",
    LogoField = "#16163A",
    LogoGlow = "drop-shadow(0 0 3px #FF2D6B) drop-shadow(0 0 9px #FF2D6B66)",
    LogoTitleSize = "40px",
    LogoLineSize = "21px",
    LogoLineSpacing = "2px",
    ReactionTilt = "0deg",
    ReactionEmojiSize = "1.4em",
    MotionReactionIn = "220ms",
    MotionReactionOut = "220ms",
    MotionReactionEase = "cubic-bezier(.2, 1.8, .4, 1)",
    Font = "Inter, system-ui, sans-serif",
    FontDisplay = "'Press Start 2P', monospace",
    FontLabel = "VT323, monospace",
    FontRank = "Inter, system-ui, sans-serif",
    FontEmoji = Emoji,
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
  { Title = "Neon", Motion = HossMotion.Snappy, Christmas = NeonChristmas }.Paced(MotionPace.Table);

  public static HossTheme Default => Wood;

  public static IReadOnlyList<HossTheme> All { get; } = [Wood, Neon];
}
