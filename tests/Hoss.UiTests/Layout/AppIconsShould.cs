using Hoss.Ui.Theme;
using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Hoss.UiTests.Layout;

/// <summary>
/// The favicon and app icons the host serves (src/Hoss.Web/wwwroot/icons, masters in assets/logo): linked from the
/// page head, each PNG the size its name says, and the iOS icon a full-bleed square with no transparency (Apple
/// rounds the corners itself). The H sits in the middle of the plaque's face by its ink, not its baseline, and the
/// wooden icon is polished brass like the logo.
/// </summary>
public sealed class AppIconsShould
{
  [Fact]
  public void BeLinkedFromThePageHeadForTheSeason()
  {
    var app = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Hoss.Web", "Components", "App.razor"));
    var head = app[..app.IndexOf("</head>", StringComparison.Ordinal)];

    head.Should().Contain("<IconLinks />", "the links come from the season (IconLinksShould)")
      .And.NotContain("<link rel=\"icon\"", "no icon is linked past the season");
  }

  [Theory]
  [InlineData("favicon-32.png", 32)]
  [InlineData("apple-touch-icon.png", 180)]
  [InlineData("icon-192.png", 192)]
  [InlineData("icon-512.png", 512)]
  [InlineData("icon-1024.png", 1024)]
  [InlineData("icon-1024-ios.png", 1024)]
  [InlineData("christmas/favicon-32.png", 32)]
  [InlineData("christmas/apple-touch-icon.png", 180)]
  [InlineData("christmas/icon-192.png", 192)]
  [InlineData("christmas/icon-512.png", 512)]
  [InlineData("christmas/icon-1024.png", 1024)]
  [InlineData("christmas/icon-1024-ios.png", 1024)]
  public void ComeInTheSizeItsNameSays(string file, int size)
  {
    var (width, height, _) = Header(Icon(file));

    (width, height).Should().Be((size, size));
  }

  [Theory]
  [InlineData("icon-1024-ios.png")]
  [InlineData("apple-touch-icon.png")]
  [InlineData("christmas/icon-1024-ios.png")]
  [InlineData("christmas/apple-touch-icon.png")]
  public void GiveApplesIconsNoTransparency(string file)
  {
    var (_, _, colourType) = Header(Icon(file));

    colourType.Should().Be(2, "truecolour without alpha: Apple applies its own mask to a full-bleed square");
  }

  [Theory]
  [InlineData("favicon.svg")]
  [InlineData("icon-wood.svg")]
  [InlineData("icon-neon.svg")]
  [InlineData("christmas/favicon.svg")]
  [InlineData("christmas/icon-wood.svg")]
  [InlineData("christmas/icon-ios.svg")]
  public void DrawTheSvgIconsWithoutAFont(string file)
  {
    var svg = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Hoss.Web", "wwwroot", "icons", file));

    svg.Should().StartWith("<svg").And.NotContain("<text", "an icon shown as an image loads no web font: its H is outlined");
  }

  // The plaque's face (and the whole plaque) is centred on (50, 50) in the icons' 100x100 viewBox.
  private const double Centre = 50;

  [Theory]
  [InlineData("src/Hoss.Web/wwwroot/icons/favicon.svg")]
  [InlineData("src/Hoss.Web/wwwroot/icons/icon-wood.svg")]
  [InlineData("src/Hoss.Web/wwwroot/icons/icon-neon.svg")]
  [InlineData("src/Hoss.Web/wwwroot/icons/icon-ios.svg")]
  [InlineData("src/Hoss.Shell/Resources/AppIcon/appicon.svg")]
  [InlineData("src/Hoss.Shell/Resources/Splash/splash.svg")]
  [InlineData("src/Hoss.Web/wwwroot/icons/christmas/favicon.svg")]
  [InlineData("src/Hoss.Web/wwwroot/icons/christmas/icon-wood.svg")]
  [InlineData("src/Hoss.Web/wwwroot/icons/christmas/icon-ios.svg")]
  public void CentreTheHsOutlineOnThePlaque(string file)
  {
    var (minX, minY, maxX, maxY) = OutlineBounds(File.ReadAllText(Path.Combine(RepositoryRoot(), file)));

    ((minX + maxX) / 2).Should().BeApproximately(Centre, 0.1, "the H's ink is centred across the face");
    ((minY + maxY) / 2).Should().BeApproximately(Centre, 0.1, "the H's ink is centred down the face, not set on a baseline");
  }

  [Theory]
  [InlineData("favicon-32.png")]
  [InlineData("apple-touch-icon.png")]
  [InlineData("icon-192.png")]
  [InlineData("icon-512.png")]
  [InlineData("icon-1024.png")]
  [InlineData("icon-1024-ios.png")]
  [InlineData("christmas/favicon-32.png")]
  [InlineData("christmas/apple-touch-icon.png")]
  [InlineData("christmas/icon-1024.png")]
  [InlineData("christmas/icon-1024-ios.png")]
  public void CentreTheRenderedHWithinAPixel(string file)
  {
    var image = Png.Decode(Icon(file));
    var (minX, minY, maxX, maxY) = image.InkBounds();
    var tolerance = Math.Max(1.0, image.Width / 512.0);

    ((minX + maxX + 1) / 2.0).Should().BeApproximately(image.Width / 2.0, tolerance, "the H's ink is centred across the icon");
    ((minY + maxY + 1) / 2.0).Should().BeApproximately(image.Height / 2.0, tolerance, "the H's ink is centred down the icon");
  }

  [Theory]
  [InlineData("src/Hoss.Web/wwwroot/icons/favicon.svg")]
  [InlineData("src/Hoss.Web/wwwroot/icons/icon-wood.svg")]
  [InlineData("src/Hoss.Web/wwwroot/icons/icon-ios.svg")]
  [InlineData("src/Hoss.Shell/Resources/AppIcon/appicon.svg")]
  [InlineData("src/Hoss.Shell/Resources/Splash/splash.svg")]
  [InlineData("src/Hoss.Web/wwwroot/icons/christmas/icon-wood.svg")]
  [InlineData("src/Hoss.Web/wwwroot/icons/christmas/icon-ios.svg")]
  public void DrawTheWoodenIconInPolishedBrass(string file)
  {
    var svg = File.ReadAllText(Path.Combine(RepositoryRoot(), file));
    var rim = Regex.Match(svg, "<rect[^>]*>").Value;
    var letter = Regex.Matches(svg, "<path[^>]*>")[^1].Value;

    rim.Should().Contain("fill=\"url(#", "the rim is a brass sheen, as on the logo");
    letter.Should().Contain("fill=\"url(#", "the H is a brass gradient, as HOSS is on the logo");
  }

  [Theory]
  [InlineData("src/Hoss.Shell/Resources/AppIcon/appicon.svg", "icon-ios.svg", 1024)]
  [InlineData("src/Hoss.Shell/Resources/Splash/splash.svg", "icon-wood.svg", 128)]
  public void GiveTheAppTheSitesIcon(string file, string siteIcon, int size)
  {
    var copy = File.ReadAllText(Path.Combine(RepositoryRoot(), file));
    var svg = copy[copy.IndexOf("<svg", StringComparison.Ordinal)..].Trim()
      .Replace($" width=\"{size}\" height=\"{size}\"", "", StringComparison.Ordinal);

    svg.Should().Be(Encoding.UTF8.GetString(Icon(siteIcon)).Trim());
  }

  [Theory]
  [InlineData("favicon.svg")]
  [InlineData("icon-wood.svg")]
  [InlineData("icon-ios.svg")]
  public void DressTheChristmasIconsInSnowAndHolly(string file)
  {
    var svg = Encoding.UTF8.GetString(Icon($"christmas/{file}"));

    svg.Should().Contain("class=\"snow\"", "snow rests on the plaque's top edge");
    svg.Should().Contain("class=\"snow-shade\"", "a cool shadow under the snow's rounded drifts gives it volume")
      .And.Contain("class=\"snow-shine\"", "and a highlight along its top");
    Regex.Matches(svg, "class=\"berry\"").Should().HaveCount(3, "a sprig of holly with three berries");
  }

  // The iOS app's alternate icon (CFBundleAlternateIcons, written by the build from AlternateAppIcon): an asset catalog
  // of its own, its one 1024 picture the site's full-bleed Christmas icon.
  private const string Catalog = "src/Hoss.Shell/Platforms/iOS/Resources/Seasonal.xcassets";

  [Fact]
  public void GiveTheAppTheChristmasIconAsAnAlternateIcon()
  {
    var root = RepositoryRoot();
    var set = Path.Combine(root, Catalog, $"{IconSet.Christmas.IosName}.appiconset");

    File.Exists(Path.Combine(root, Catalog, "Contents.json")).Should().BeTrue("an asset catalog has its own Contents.json");
    File.ReadAllText(Path.Combine(set, "Contents.json")).Should()
      .Contain("\"filename\" : \"icon-1024.png\"").And.Contain("\"size\" : \"1024x1024\"").And.Contain("\"platform\" : \"ios\"");
    File.ReadAllBytes(Path.Combine(set, "icon-1024.png")).Should().Equal(Icon("christmas/icon-1024-ios.png"));
  }

  [Fact]
  public void DeclareTheAlternateIconToTheBuild()
  {
    var project = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Hoss.Shell", "Hoss.Shell.csproj"));

    project.Should().Contain($"<AlternateAppIcon Include=\"{IconSet.Christmas.IosName}\" />");
  }

  /// <summary>The bounding box of the H: every coordinate of the icon's last path (the H's face), in viewBox units.</summary>
  private static (double MinX, double MinY, double MaxX, double MaxY) OutlineBounds(string svg)
  {
    var path = Regex.Matches(svg, "<path[^>]*\\sd=\"([^\"]+)\"")[^1].Groups[1].Value;
    var numbers = Regex.Matches(path, @"-?\d+(?:\.\d+)?").Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();
    var xs = numbers.Where((_, i) => i % 2 == 0).ToArray();
    var ys = numbers.Where((_, i) => i % 2 == 1).ToArray();
    return (xs.Min(), ys.Min(), xs.Max(), ys.Max());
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

  /// <summary>A decoded 8-bit RGB or RGBA PNG (what the renderer writes), enough to find the H's ink.</summary>
  private sealed record Png(int Width, int Height, int Channels, byte[] Pixels)
  {
    public static Png Decode(byte[] png)
    {
      var (width, height, colourType) = Header(png);
      png[24].Should().Be(8, "the renderer writes 8-bit channels");
      png[28].Should().Be(0, "the renderer writes non-interlaced PNGs");
      var channels = colourType switch { 2 => 3, 6 => 4, _ => throw new NotSupportedException($"PNG colour type {colourType}") };

      using var idat = new MemoryStream();
      for (var at = 8; at < png.Length;)
      {
        var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at, 4));
        if (Encoding.ASCII.GetString(png, at + 4, 4) == "IDAT")
          idat.Write(png, at + 8, length);
        at += 12 + length;
      }
      idat.Position = 0;
      using var inflated = new MemoryStream();
      using (var zlib = new ZLibStream(idat, CompressionMode.Decompress))
        zlib.CopyTo(inflated);
      var raw = inflated.ToArray();

      var stride = width * channels;
      var pixels = new byte[height * stride];
      for (var y = 0; y < height; y++)
      {
        var filter = raw[y * (stride + 1)];
        for (var x = 0; x < stride; x++)
        {
          int a = x >= channels ? pixels[y * stride + x - channels] : 0;
          int b = y > 0 ? pixels[(y - 1) * stride + x] : 0;
          int c = x >= channels && y > 0 ? pixels[(y - 1) * stride + x - channels] : 0;
          int value = raw[y * (stride + 1) + 1 + x];
          pixels[y * stride + x] = (byte)(filter switch
          {
            0 => value,
            1 => value + a,
            2 => value + b,
            3 => value + (a + b) / 2,
            4 => value + Paeth(a, b, c),
            _ => throw new NotSupportedException($"PNG filter {filter}"),
          });
        }
      }
      return new Png(width, height, channels, pixels);
    }

    /// <summary>
    /// The ink box of the H: the bright (brass or neon) pixels inside the frame and clear of the rivets (viewBox 21 to
    /// 79 both ways), where everything else is the plaque's dark face or the H's dark outline.
    /// </summary>
    public (int MinX, int MinY, int MaxX, int MaxY) InkBounds()
    {
      int from = (int)Math.Ceiling(Width * 0.21), to = (int)Math.Floor(Width * 0.79);
      int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
      for (var y = from; y < to; y++)
        for (var x = from; x < to; x++)
        {
          var at = (y * Width + x) * Channels;
          if (Pixels[at] + Pixels[at + 1] < 260)
            continue;
          (minX, minY, maxX, maxY) = (Math.Min(minX, x), Math.Min(minY, y), Math.Max(maxX, x), Math.Max(maxY, y));
        }
      maxX.Should().BeGreaterThan(minX, "the icon has an H");
      return (minX, minY, maxX, maxY);
    }

    private static int Paeth(int a, int b, int c)
    {
      int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
      return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }
  }
}
