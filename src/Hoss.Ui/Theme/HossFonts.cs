using System.Text;

namespace Hoss.Ui.Theme;

/// <summary>One self-hosted font file (latin subset, woff2) under <c>src/Hoss.Ui/wwwroot/fonts</c>.</summary>
public sealed record FontFace(string Family, int Weight, string File);

/// <summary>
/// The faces the themes use, self-hosted by this library at <c>_content/Hoss.Ui/fonts</c> (from the
/// @fontsource npm packages; SIL OFL 1.1, licences next to the files). No request leaves for a font CDN,
/// and a MAUI shell gets the same files from the RCL.
/// </summary>
public static class HossFonts
{
  public const string Path = "_content/Hoss.Ui/fonts";

  public static IReadOnlyList<FontFace> Faces { get; } =
  [
    new("Alfa Slab One", 400, "alfa-slab-one-latin-400-normal.woff2"),
    new("Zilla Slab", 500, "zilla-slab-latin-500-normal.woff2"),
    new("Zilla Slab", 600, "zilla-slab-latin-600-normal.woff2"),
    new("Zilla Slab", 700, "zilla-slab-latin-700-normal.woff2"),
    new("Press Start 2P", 400, "press-start-2p-latin-400-normal.woff2"),
    new("VT323", 400, "vt323-latin-400-normal.woff2"),
    new("Inter", 400, "inter-latin-400-normal.woff2"),
    new("Inter", 600, "inter-latin-600-normal.woff2"),
    new("Inter", 700, "inter-latin-700-normal.woff2"),
    new("Inter", 800, "inter-latin-800-normal.woff2"),
  ];

  /// <summary>One <c>@font-face</c> per file. Rendered once by <see cref="HossThemeProvider"/>.</summary>
  public static string Css { get; } = Build();

  private static string Build()
  {
    var css = new StringBuilder();
    foreach (var face in Faces)
      css.Append("@font-face { font-family: '").Append(face.Family).Append("'; font-style: normal; font-weight: ")
        .Append(face.Weight).Append("; font-display: swap; src: url('").Append(Path).Append('/').Append(face.File)
        .Append("') format('woff2'); } ");
    return css.ToString().TrimEnd();
  }
}
