namespace Hoss.Ui.Theme;

/// <summary>A seasonal layer drawn on top of the theme; <see cref="None"/> the rest of the year.</summary>
public enum Season
{
  None,
  Christmas,
}

/// <summary>How a theme dresses for the season: an old-town folk Christmas (wood) or an arcade one (neon).</summary>
public enum SeasonStyle
{
  Folk,
  Arcade,
}

/// <summary>
/// Which season it is on this device's calendar, read through the injected <see cref="TimeProvider"/>: Christmas from
/// December 1 to January 6 (Twelfth Night), nothing the rest of the year. <see cref="Forced"/> is the tests' hook (and
/// any host's): it pins the season whatever the date.
/// </summary>
public sealed class SeasonCalendar(TimeProvider clock)
{
  /// <summary>The season to show whatever the date; null follows the calendar.</summary>
  public Season? Forced { get; set; }

  /// <summary>The season to show now.</summary>
  public Season Today => Forced ?? For(DateOnly.FromDateTime(clock.GetLocalNow().DateTime));

  /// <summary>The season on a given day.</summary>
  public static Season For(DateOnly day) =>
    day.Month == 12 || (day.Month == 1 && day.Day <= 6) ? Season.Christmas : Season.None;
}

/// <summary>
/// The season as the page shows it, cascaded by <see cref="HossThemeProvider"/> (null out of season): components that
/// carry a seasonal touch draw it only when there is one, in the theme's <see cref="Style"/>.
/// </summary>
public sealed record SeasonLook(Season Season, SeasonStyle Style)
{
  /// <summary>The value of the decorations' <c>data-season</c> attribute.</summary>
  public string Name => Season.ToString().ToLowerInvariant();

  /// <summary>The value of the decorations' <c>data-style</c> attribute.</summary>
  public string StyleName => Style.ToString().ToLowerInvariant();
}

/// <summary>
/// The Christmas layer's tokens for one theme, as <c>--hoss-xmas-{kebab-name}</c> CSS variables (only while the season
/// is on). Every colour here is checked by ChristmasThemeShould like the theme's own.
/// </summary>
public sealed record ChristmasPalette
{
  public required SeasonStyle Style { get; init; }

  /// <summary>Falling snow and the snowflakes elsewhere (a graphic on the page ground: 3:1).</summary>
  public required string Snow { get; init; }

  /// <summary>How solid the falling snow is (it stays behind everything).</summary>
  public required string SnowOpacity { get; init; }

  /// <summary>
  /// What gives the snow its volume (a CSS filter on every flake and snow cap): two soft shadows below it on folk snow,
  /// a tight glow and a wide one on arcade snow.
  /// </summary>
  public required string SnowVolume { get; init; }

  /// <summary>The highlight along each flake's arms and a snow cap's top: the lightest part of the snow.</summary>
  public required string SnowShine { get; init; }

  /// <summary>The snow resting on the logo's top edge and its shadow.</summary>
  public required string SnowCap { get; init; }
  public required string SnowShade { get; init; }

  /// <summary>The crease under a snow cap's lip on a button: the darkest part of the snow (a glowing rim on neon).</summary>
  public required string SnowDeep { get; init; }

  /// <summary>
  /// The shadow a snow cap casts onto the button it lies on (a CSS filter): a soft shadow below it on folk snow, a glow
  /// round it on arcade snow.
  /// </summary>
  public required string SnowCast { get; init; }

  /// <summary>Holly leaves (a light and a dark side) and berries.</summary>
  public required string Holly { get; init; }
  public required string HollyShade { get; init; }
  public required string Berry { get; init; }

  /// <summary>The star (the hand summary on neon) and its glow.</summary>
  public required string Star { get; init; }
  public required string Glow { get; init; }

  /// <summary>The string of lights on the neon logo: the wire and four bulb colours.</summary>
  public required string Wire { get; init; }
  public required string Bulb1 { get; init; }
  public required string Bulb2 { get; init; }
  public required string Bulb3 { get; init; }
  public required string Bulb4 { get; init; }

  /// <summary>
  /// The face-down cards, wrapped like presents: a ribbon tied across the theme's stripes, sprinkled with snowflakes like
  /// wrapping paper. Replaces the theme's card back.
  /// </summary>
  public required string CardBack { get; init; }

  /// <summary>
  /// The faded figures in the background (the three wise men and the star they follow, behind the landing page): very
  /// low contrast, at <see cref="FadedOpacity"/>, never behind anything a player reads.
  /// </summary>
  public required string Faded { get; init; }
  public required string FadedOpacity { get; init; }

  /// <summary>The nativity's line on the hand result's banner (carved on wood, a glowing tube on neon): 3:1 on it.</summary>
  public required string Carving { get; init; }

  /// <summary>
  /// A soft patch of the page's own ground behind text that has none (the landing page's tagline, the lobby's waiting
  /// line): the falling snow passes behind it, never behind the letters.
  /// </summary>
  public required string TextGround { get; init; }

  /// <summary>
  /// The blizzard's haze (Snowfall's veil, behind the page): the snow's colour towards the screen's edges, clear in the
  /// middle where the page's words are; drawn at a fraction of the blizzard's strength.
  /// </summary>
  public required string SnowHaze { get; init; }
}
