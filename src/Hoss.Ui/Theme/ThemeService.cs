namespace Hoss.Ui.Theme;

public sealed class ThemeService(IReadOnlyList<HossTheme> themes)
{
  public IReadOnlyList<HossTheme> Themes => themes;

  public HossTheme Current => throw new NotImplementedException();

  public event Action? Changed;

  public void Select(string name) => Changed?.Invoke();
}
