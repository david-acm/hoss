using MudBlazor;

namespace Hoss.Ui.Theme;

/// <summary>A named theme: a palette and what is built from it.</summary>
public sealed record HossTheme(string Name, HossPalette Palette)
{
  public MudTheme MudTheme => throw new NotImplementedException();

  public string CssVariables => throw new NotImplementedException();
}
