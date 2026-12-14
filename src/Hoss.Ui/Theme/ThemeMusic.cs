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

  public static string For(string theme) => theme == HossThemes.Neon.Name ? NightShift : BrassRailWaltz;
}
