namespace Hoss.Web;

/// <summary>
/// The browser security headers on every response (#295): what the page may load, that no other site may frame it, no
/// MIME sniffing, the referrer kept to the origin, the device features the game never uses switched off, and outside
/// Development HTTPS only. Not yet sent: see <see cref="For"/>.
/// </summary>
public static class SecurityHeaders
{
  /// <summary>The headers for one response, from the environment and the host the request names.</summary>
  public static IReadOnlyList<(string Name, string Value)> For(bool development, string? host) =>
    throw new NotImplementedException();

  public static WebApplication UseHossSecurityHeaders(this WebApplication app) => app;
}
