namespace Hoss.Ui.Theme;

/// <summary>Which background tune each theme plays (hoss-music.js, docs/sound-and-haptics.md).</summary>
public static class ThemeMusic
{
  public static IReadOnlyList<string> Tunes { get; } = [];

  public static string For(string theme) => throw new NotImplementedException();
}
