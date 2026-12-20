namespace Hoss.Ui.Theme;

/// <summary>
/// The current theme, per circuit (scoped). <see cref="HossThemeProvider"/> renders it and re-renders on
/// <see cref="Changed"/>. Nothing calls <see cref="Select"/> yet; a picker can come later.
/// </summary>
public sealed class ThemeService(IReadOnlyList<HossTheme> themes)
{
  public IReadOnlyList<HossTheme> Themes => themes;

  public HossTheme Current { get; private set; } = themes[0];

  public event Action? Changed;

  public void Select(string name)
  {
    Current = themes.FirstOrDefault(t => t.Name == name)
      ?? throw new ArgumentException($"There is no theme named '{name}'.", nameof(name));
    Changed?.Invoke();
  }
}
