using System.Buffers.Binary;

namespace Hoss.UiTests.Layout;

/// <summary>
/// The favicon and app icons the host serves (src/Hoss.Web/wwwroot/icons, masters in assets/logo): linked from the
/// page head, each PNG the size its name says, and the iOS icon a full-bleed square with no transparency (Apple
/// rounds the corners itself).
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
