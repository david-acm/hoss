namespace Hoss.Ui.Theme;

/// <summary>The registry of themes.</summary>
public static class HossThemes
{
  public static HossTheme Default { get; } = new("default", null!);

  public static IReadOnlyList<HossTheme> All { get; } = [Default];
}
