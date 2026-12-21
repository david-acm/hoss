namespace Hoss.Ui;

/// <summary>
/// The web landing page's App Store download link for iOS mobile browsers (issue 315).
/// The web host supplies the App Store listing URL (defaulting to Hoss's Apple ID 6846854536, or overridden by
/// configuration). The native iOS app passes no listing, so the web download button never appears inside the iOS app.
/// An empty, missing, or non-App-Store URL leaves the link unavailable so no blank or broken link is rendered.
/// </summary>
public sealed class AppStoreListing(Uri? url = null)
{
  public const string DefaultAppleId = "6846854536";

  public static readonly Uri DefaultUrl = new($"https://apps.apple.com/app/id{DefaultAppleId}");

  private readonly Uri? _url = Validate(url);

  public bool Available => _url is not null;

  public Uri? Url => _url;

  public static Uri? Parse(string? value)
  {
    if (string.IsNullOrWhiteSpace(value))
      return null;
    var trimmed = value.Trim();
    if (trimmed.All(char.IsAsciiDigit))
      return new Uri($"https://apps.apple.com/app/id{trimmed}");
    return Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ? Validate(uri) : null;
  }

  private static Uri? Validate(Uri? uri) =>
    uri is { IsAbsoluteUri: true }
    && uri.Scheme == Uri.UriSchemeHttps
    && uri.Host.Equals("apps.apple.com", StringComparison.OrdinalIgnoreCase)
    && uri.AbsolutePath.Length > 1
      ? uri
      : null;
}
