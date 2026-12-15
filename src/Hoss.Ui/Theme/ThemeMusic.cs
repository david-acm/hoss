namespace Hoss.Ui.Theme;

/// <summary>
/// Which background music each theme plays (hoss-music.js; rendered by tools/music, docs/sound-and-haptics.md#music):
/// the wooden table a dulcimer waltz, neon a soft chiptune, each looped. In the Christmas season (a <see cref="SeasonLook"/>)
/// the theme plays its carols instead, arranged in its style: Silent Night, Deck the Halls and Jingle Bells, each played
/// through and then another, shuffled (the module's playlist of that name). A theme without its own tune plays the wooden
/// table's.
/// </summary>
public static class ThemeMusic
{
  public const string BrassRailWaltz = "brass-rail-waltz";
  public const string NightShift = "night-shift";

  /// <summary>The playlists of the carols, one per season style.</summary>
  public const string ChristmasFolk = "christmas-folk";
  public const string ChristmasArcade = "christmas-arcade";

  private static readonly string[] CarolNames = ["silent-night", "deck-the-halls", "jingle-bells"];

  /// <summary>The theme tunes, which loop.</summary>
  public static IReadOnlyList<string> Loops { get; } = [BrassRailWaltz, NightShift];

  /// <summary>Every tune shipped in wwwroot/music: the loops and every carol in both styles.</summary>
  public static IReadOnlyList<string> Tunes { get; } = [.. Loops, .. Carols(SeasonStyle.Folk), .. Carols(SeasonStyle.Arcade)];

  /// <summary>The carols arranged in a season style (files <c>&lt;carol&gt;-folk</c> / <c>&lt;carol&gt;-arcade</c>).</summary>
  public static IReadOnlyList<string> Carols(SeasonStyle style) =>
    [.. CarolNames.Select(carol => $"{carol}-{style.ToString().ToLowerInvariant()}")];

  /// <summary>What the theme plays: its carols' playlist in season, its own tune the rest of the year.</summary>
  public static string For(string theme, SeasonLook? season = null) =>
    season is { Style: var style } ? (style == SeasonStyle.Arcade ? ChristmasArcade : ChristmasFolk)
    : theme == HossThemes.Neon.Name ? NightShift : BrassRailWaltz;
}
