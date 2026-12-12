namespace Hoss.Ui.Theme;

/// <summary>One self-hosted font file (latin subset, woff2) under <c>src/Hoss.Ui/wwwroot/fonts</c>.</summary>
public sealed record FontFace(string Family, int Weight, string File);

/// <summary>The faces the themes use, served by this library at <c>_content/Hoss.Ui/fonts</c>.</summary>
public static class HossFonts
{
  public static IReadOnlyList<FontFace> Faces { get; } = [];

  public static string Css => "";
}
