using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace Hoss.UiTests.Layout;

/// <summary>
/// The favicon and app icons the host serves (src/Hoss.Web/wwwroot/icons, masters in assets/logo): linked from the
/// page head, each PNG the size its name says, and the iOS icon a full-bleed square with no transparency (Apple
/// rounds the corners itself). The plaque has the landing marker's arched top (the H stays straight); Apple's icons set
/// it on the wooden table's colour.
/// </summary>
public sealed class AppIconsShould
{
  [Theory]
  [InlineData("<link rel=\"icon\" href=\"icons/favicon.svg\" type=\"image/svg+xml\" />")]
  [InlineData("<link rel=\"icon\" href=\"icons/favicon-32.png\" type=\"image/png\" sizes=\"32x32\" />")]
  [InlineData("<link rel=\"apple-touch-icon\" href=\"icons/apple-touch-icon.png\" sizes=\"180x180\" />")]
  public void BeLinkedFromThePageHead(string link)
  {
    var app = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Hoss.Web", "Components", "App.razor"));
    var head = app[..app.IndexOf("</head>", StringComparison.Ordinal)];

    head.Should().Contain(link);
  }

  [Theory]
  [InlineData("favicon-32.png", 32)]
  [InlineData("apple-touch-icon.png", 180)]
  [InlineData("icon-192.png", 192)]
  [InlineData("icon-512.png", 512)]
  [InlineData("icon-1024.png", 1024)]
  [InlineData("icon-1024-ios.png", 1024)]
  public void ComeInTheSizeItsNameSays(string file, int size)
  {
    var (width, height, _) = Header(Icon(file));

    (width, height).Should().Be((size, size));
  }

  [Theory]
  [InlineData("icon-1024-ios.png")]
  [InlineData("apple-touch-icon.png")]
  public void GiveApplesIconsNoTransparency(string file)
  {
    var (_, _, colourType) = Header(Icon(file));

    colourType.Should().Be(2, "truecolour without alpha: Apple applies its own mask to a full-bleed square");
  }

  [Theory]
  [InlineData("favicon.svg")]
  [InlineData("icon-wood.svg")]
  [InlineData("icon-neon.svg")]
  public void DrawTheSvgIconsWithoutAFont(string file)
  {
    var svg = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Hoss.Web", "wwwroot", "icons", file));

    svg.Should().StartWith("<svg").And.NotContain("<text", "an icon shown as an image loads no web font: its H is outlined");
  }

  [Theory]
  [InlineData("favicon.svg")]
  [InlineData("icon-wood.svg")]
  [InlineData("icon-neon.svg")]
  public void ShapeThePlaqueLikeTheMarkersArchedPlate(string file)
  {
    var svg = IconSvg(file);

    FirstShapes(svg, 1)[0].Should().MatchRegex("^<path d=\"M[^\"]* Q[^\"]*\"", "the plaque's top is the marker's arch");
    svg.Should().NotContain("rx=", "not a rounded square");
  }

  [Fact]
  public void SetTheIosPlaqueOnAFullBleedWoodSquare()
  {
    var shapes = FirstShapes(IconSvg("icon-ios.svg"), 2);

    shapes[0].Should().Be("<rect width=\"100\" height=\"100\" fill=\"#3A2416\"/>", "the wooden table's colour fills the square");
    shapes[1].Should().MatchRegex("^<path d=\"M[^\"]* Q[^\"]*\"", "the arched plaque sits on it");
  }

  [Theory]
  [InlineData("icon-1024-ios.png")]
  [InlineData("apple-touch-icon.png")]
  public void PaintApplesIconCornersInTheWoodTablesColour(string file)
  {
    TopLeftPixel(Icon(file)).Should().Be((0x3A, 0x24, 0x16), "the square around the arched plaque is the wooden table");
  }

  private static string IconSvg(string file) =>
    File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Hoss.Web", "wwwroot", "icons", file));

  private static string[] FirstShapes(string svg, int count) =>
    Regex.Matches(svg[(svg.IndexOf('>') + 1)..], "<[^>]+>").Take(count).Select(m => m.Value).ToArray();

  /// <summary>The first pixel of an 8-bit RGB PNG: whatever the row's filter, it is stored as is.</summary>
  private static (int R, int G, int B) TopLeftPixel(byte[] png)
  {
    using var idat = new MemoryStream();
    for (var at = 8; at < png.Length;)
    {
      var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at, 4));
      if (png.AsSpan(at + 4, 4).SequenceEqual("IDAT"u8))
        idat.Write(png, at + 8, length);
      at += length + 12;
    }
    idat.Position = 0;
    using var inflate = new ZLibStream(idat, CompressionMode.Decompress);
    var row = new byte[4];
    inflate.ReadExactly(row);
    return (row[1], row[2], row[3]);
  }

  private static byte[] Icon(string file) =>
    File.ReadAllBytes(Path.Combine(RepositoryRoot(), "src", "Hoss.Web", "wwwroot", "icons", file));

  /// <summary>Width, height and colour type from the PNG IHDR chunk.</summary>
  private static (int Width, int Height, byte ColourType) Header(byte[] png) =>
    (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)), png[25]);

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
