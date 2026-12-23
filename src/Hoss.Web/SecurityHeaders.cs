using System.Text.RegularExpressions;

namespace Hoss.Web;

/// <summary>
/// The browser security headers on every response (#295): what the page may load (a content security policy), that no
/// other site may frame it, no MIME sniffing, the referrer kept to the origin, the device features the game never uses
/// switched off, and outside Development HTTPS only.
/// <para>
/// The policy fits what the page loads today: scripts and styles from the site itself (Blazor, MudBlazor, Hoss.Ui's
/// modules), inline styles (MudBlazor and the components' style attributes), images, fonts and music from the site, and
/// the live connection to the site's own host (SignalR's WebSocket; <c>'self'</c> covers it in newer browsers, the
/// <c>wss://</c> host in older Safari). No inline script and no eval. The iOS app loads its pages from the app itself
/// (Hoss.Shell's wwwroot), so this policy never applies to it; its API calls are unaffected. A new script, style, font or
/// connection from another site needs a line here first (the E2E test SecurityPolicyShould fails otherwise).
/// </para>
/// <para>
/// HSTS is sent by hand rather than by <c>UseHsts</c>: behind Azure's ingress the request reaches the app as plain HTTP,
/// and <c>UseHsts</c> only answers HTTPS requests. The site is HTTPS only at the ingress already.
/// </para>
/// </summary>
public static partial class SecurityHeaders
{
  /// <summary>The headers for one response, from the environment and the host the request names.</summary>
  public static IReadOnlyList<(string Name, string Value)> For(bool development, string? host)
  {
    var connect = "'self'";
    // The request's host goes into the policy only when it is a plain host name (and port): a forged Host header
    // cannot add a directive or a source.
    if (host is not null && PlainHost().IsMatch(host))
      connect += $" wss://{host}";
    if (development)
      connect += " ws://localhost:* wss://localhost:*";   // dotnet watch's browser refresh

    string[] policy =
    [
      "default-src 'self'",
      "script-src 'self'",
      "style-src 'self' 'unsafe-inline'",
      "img-src 'self' data: blob:",
      "font-src 'self' data:",
      "media-src 'self' blob:",
      $"connect-src {connect}",
      "object-src 'none'",
      "base-uri 'self'",
      "form-action 'self'",
      "frame-ancestors 'none'",
    ];

    List<(string, string)> headers =
    [
      ("Content-Security-Policy", string.Join("; ", policy)),
      ("X-Content-Type-Options", "nosniff"),
      ("X-Frame-Options", "DENY"),
      ("Referrer-Policy", "strict-origin-when-cross-origin"),
      // Off for the features Hoss never uses. Motion and orientation (the Christmas snow's tilt) stay allowed.
      ("Permissions-Policy", "camera=(), microphone=(), geolocation=(), payment=(), usb=()"),
    ];
    if (!development)
      headers.Add(("Strict-Transport-Security", "max-age=31536000"));
    return headers;
  }

  /// <summary>Sends <see cref="For"/>'s headers with every response: pages, the API, the hub, static files and probes.</summary>
  public static WebApplication UseHossSecurityHeaders(this WebApplication app)
  {
    var development = app.Environment.IsDevelopment();
    app.Use((context, next) =>
    {
      var headers = context.Response.Headers;
      foreach (var (name, value) in For(development, context.Request.Host.Value))
        headers[name] = value;
      return next(context);
    });
    return app;
  }

  [GeneratedRegex(@"^[A-Za-z0-9.-]+(:[0-9]{1,5})?$")]
  private static partial Regex PlainHost();
}
