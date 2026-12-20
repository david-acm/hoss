using System.Globalization;

namespace Hoss.Ui;

public static class GameLink
{
  public const string Host = "playhoss.app";

  public static string? Route(Uri uri)
  {
    if (!uri.IsAbsoluteUri
        || !uri.IsDefaultPort
        || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
        || !string.Equals(uri.Host, Host, StringComparison.OrdinalIgnoreCase))
      return null;

    var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
    if (segments.Length != 2
        || !string.Equals(segments[0], "games", StringComparison.Ordinal)
        || !int.TryParse(segments[1], NumberStyles.None, CultureInfo.InvariantCulture, out var gameId)
        || gameId <= 0)
      return null;

    return $"/games/{gameId.ToString(CultureInfo.InvariantCulture)}";
  }
}
