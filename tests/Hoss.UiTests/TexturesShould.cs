using System.Buffers.Binary;
using System.Text.RegularExpressions;
using Hoss.Ui.Theme;

namespace Hoss.UiTests;

/// <summary>
/// The wooden table's textures (the walnut planks, the felt's nap, the card stock) and the mission path's land (grass,
/// leaves, a dirt road, sand, asphalt) are tiles rendered by tools/textures/render.py and served by this library from
/// <c>/_content/Hoss.Ui/textures</c>: our own files, no other host, small, and drawn at more than one device pixel per CSS
/// pixel so a phone's 2x/3x screen keeps them sharp. The address is from the site's root: a relative url() in a custom property resolves against the stylesheet that uses
/// it (the scoped CSS bundle, for the felt), not the page, and the felt drew nothing.
/// </summary>
public sealed partial class TexturesShould
{
  private const string Folder = "/_content/Hoss.Ui/textures/";

  /// <summary>Every tile together (bytes): the owner's budget for the textures.</summary>
  private const long Budget = 150 * 1024;

  private static IEnumerable<(string Theme, string Token, string Value)> Backgrounds() =>
    from theme in HossThemes.All
    from token in typeof(HossPalette).GetProperties().Where(p => p.PropertyType == typeof(string))
    let value = (string)token.GetValue(theme.Palette)!
    where value.Contains("url(")
    select (theme.Name, token.Name, value);

  private static IEnumerable<(string Theme, string Token, string File, double Width, double Height)> Tiles() =>
    from b in Backgrounds()
    from Match m in Tile().Matches(b.Value)
    select (b.Theme, b.Token, m.Groups["file"].Value, double.Parse(m.Groups["w"].Value), double.Parse(m.Groups["h"].Value));

  [Fact]
  public void DrawTheWoodenTablesPlanksFromATileOfItsOwn()
  {
    HossThemes.Wood.Palette.Page.Should().Contain($"url('{Folder}walnut-planks.webp')");
  }

  [Fact]
  public void PrintTheWoodenTablesCardsOnCardStock()
  {
    HossThemes.Wood.Palette.CardStock.Should().Contain($"url('{Folder}card-stock.webp')")
      .And.EndWith(HossThemes.Wood.Palette.CardFace, "the face's own colour is under the paper's tooth");
    HossThemes.Neon.Palette.CardStock.Should().Be(HossThemes.Neon.Palette.CardFace, "neon's cards stay flat");
  }

  [Theory]
  [InlineData("src/Hoss.Ui/Components/PlayingCard/PlayingCard.razor.css")]
  [InlineData("src/Hoss.Ui/Components/BidCards/BidCards.razor.css")]
  public void DrawEveryCardFaceOnTheStock(string file)
  {
    var css = File.ReadAllText(Path.Join(RepositoryRoot(), file));

    css.Should().Contain("background: var(--hoss-card-stock);").And.NotContain("background: var(--hoss-card-face);");
  }

  [Fact]
  public void LoadEveryTextureFromThisLibraryAndNoOtherHost()
  {
    foreach (var (theme, token, value) in Backgrounds())
      foreach (Match url in Url().Matches(value))
        url.Groups["src"].Value.Should().Match(src => src.StartsWith(Folder) || src.StartsWith("data:image/svg+xml,"),
          $"{token} in {theme} draws only this library's own tiles or inline drawings");

    foreach (var (_, token, file, _, _) in Tiles())
      File.Exists(Path.Join(Wwwroot(), "textures", file)).Should().BeTrue($"{token}'s {file} is served from {Folder}");
  }

  [Fact]
  public void KeepEveryTileTogetherUnderTheBudget()
  {
    var files = Directory.GetFiles(Path.Join(Wwwroot(), "textures"));

    files.Should().NotBeEmpty();
    files.Sum(f => new FileInfo(f).Length).Should().BeLessThanOrEqualTo(Budget, "the textures stay small (tools/textures/render.py)");
  }

  [Fact]
  public void DrawEveryTileAtItsOwnShapeAndSharpOnAHighDensityScreen()
  {
    Tiles().Should().NotBeEmpty();
    foreach (var (theme, token, file, width, height) in Tiles())
    {
      var (pixelsWide, pixelsHigh) = WebpSize(File.ReadAllBytes(Path.Join(Wwwroot(), "textures", file)));
      (pixelsWide / width).Should().BeApproximately(pixelsHigh / height, 0.02, $"{file} keeps its shape in {token} ({theme})");
      (pixelsWide / width).Should().BeGreaterThanOrEqualTo(1.5, $"{file} has at least 1.5 pixels per CSS pixel in {token} ({theme})");
    }
  }

  /// <summary>The mission path draws with the same tiles, and with the land's own (hoss-missions-art.js, TILES).</summary>
  [Fact]
  public void DrawTheMissionsTilesAtTheirOwnShapeAndSharp()
  {
    var table = MissionTiles().Match(File.ReadAllText(Path.Join(Wwwroot(), "hoss-missions-art.js"))).Groups["tiles"].Value;
    var tiles = MissionTile().Matches(table);

    tiles.Select(t => $"{t.Groups["file"].Value}.webp").Should().BeEquivalentTo(Directory.GetFiles(Path.Join(Wwwroot(), "textures")).Select(Path.GetFileName), "no tile is shipped that nothing draws");
    foreach (Match tile in tiles)
    {
      var (pixelsWide, pixelsHigh) = WebpSize(File.ReadAllBytes(Path.Join(Wwwroot(), "textures", $"{tile.Groups["file"].Value}.webp")));
      (pixelsWide / double.Parse(tile.Groups["w"].Value)).Should().BeApproximately(pixelsHigh / double.Parse(tile.Groups["h"].Value), 0.02, tile.Value)
        .And.BeGreaterThanOrEqualTo(1.5, tile.Value);
    }
  }

  [Fact]
  public void ShipEveryTileWithTheScriptThatRendersIt()
  {
    File.Exists(Path.Join(RepositoryRoot(), "tools", "textures", "render.py")).Should().BeTrue();
    foreach (var file in Directory.GetFiles(Path.Join(Wwwroot(), "textures")))
      File.ReadAllText(Path.Join(RepositoryRoot(), "tools", "textures", "render.py"))
        .Should().Contain($"\"{Path.GetFileName(file)}\"", $"{Path.GetFileName(file)} is rendered by tools/textures/render.py");
  }

  /// <summary>The canvas size of a WebP file: lossy (VP8), lossless (VP8L) or extended (VP8X).</summary>
  private static (int Width, int Height) WebpSize(byte[] webp)
  {
    var chunk = System.Text.Encoding.ASCII.GetString(webp, 12, 4);
    return chunk switch
    {
      "VP8 " => (BinaryPrimitives.ReadUInt16LittleEndian(webp.AsSpan(26)) & 0x3FFF, BinaryPrimitives.ReadUInt16LittleEndian(webp.AsSpan(28)) & 0x3FFF),
      "VP8L" => (1 + ((webp[21] | webp[22] << 8) & 0x3FFF), 1 + ((webp[22] >> 6 | webp[23] << 2 | webp[24] << 10) & 0x3FFF)),
      "VP8X" => (1 + (webp[24] | webp[25] << 8 | webp[26] << 16), 1 + (webp[27] | webp[28] << 8 | webp[29] << 16)),
      _ => throw new InvalidOperationException($"Not a WebP file ({chunk})."),
    };
  }

  [GeneratedRegex(@"url\(['""]?(?<src>[^'"")]+)['""]?\)")]
  private static partial Regex Url();

  [GeneratedRegex(@"url\('/_content/Hoss\.Ui/textures/(?<file>[^']+)'\)[^,/]*/\s*(?<w>[\d.]+)px\s+(?<h>[\d.]+)px")]
  private static partial Regex Tile();

  [GeneratedRegex(@"export const TILES = \{(?<tiles>[^}]+)\}")]
  private static partial Regex MissionTiles();

  [GeneratedRegex(@"'?(?<file>[a-z-]+)'?: \[(?<w>\d+), (?<h>\d+)\]")]
  private static partial Regex MissionTile();

  private static string Wwwroot() => Path.Join(RepositoryRoot(), "src", "Hoss.Ui", "wwwroot");

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Join(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
