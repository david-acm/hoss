namespace Hoss.Ui.Theme;

/// <summary>
/// Which background tune each theme plays (hoss-music.js; the loops are rendered by tools/music, docs/sound-and-haptics.md):
/// the wooden table a dulcimer waltz, neon a soft chiptune. A theme without its own tune plays the wooden table's.
/// </summary>
public static class ThemeMusic
{
  public const string BrassRailWaltz = "brass-rail-waltz";
  public const string NightShift = "night-shift";

  /// <summary>Every tune shipped in wwwroot/music.</summary>
  public static IReadOnlyList<string> Tunes { get; } = [BrassRailWaltz, NightShift];

  /// <summary>The theme tunes, which loop.</summary>
  public static IReadOnlyList<string> Loops => throw new NotImplementedException();

  /// <summary>The carols arranged in a season style.</summary>
  public static IReadOnlyList<string> Carols(SeasonStyle style) => throw new NotImplementedException();

  public static string For(string theme, SeasonLook? season = null) => theme == HossThemes.Neon.Name ? NightShift : BrassRailWaltz;
}
