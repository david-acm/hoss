namespace Hoss.Ui.Text;

public static class LanguageChoice
{
  public static Language For(bool flagOn, string? picked, IReadOnlyList<string> preferred) => throw new NotImplementedException();

  public static Language? FromTag(string? tag) => tag == "es" ? Language.Spanish : tag == "en" ? Language.English : null;
}
