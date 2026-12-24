using Microsoft.AspNetCore.Components;

namespace Hoss.Ui;

/// <summary>
/// How the UI opens a page outside the game: GitHub, and the privacy policy and support when opened from the table
/// (docs/decisions/0008-shared-contracts.md). On the web the browser does it, in a new tab. A host with no tabs (the iOS
/// app's web view) passes <paramref name="open"/>, which takes the page to the system browser at the site's own address.
/// Rendered by <c>Components/ExternalLink</c>. These are the addresses the browser or a player gets, never where the host
/// calls the API (<see cref="ApiAddress"/>): <paramref name="site"/> is the site's address for a host whose pages come from
/// elsewhere (the iOS app), null for the page's own origin (the web).
/// </summary>
public sealed class ExternalLinks(Uri? site = null, Func<Uri, Task>? open = null)
{
  /// <summary>
  /// Marks a site page the app opens in the system browser, so the page shows no outside tip link there (issue 305:
  /// the app must not lead to an outside payment link).
  /// </summary>
  public const string FromApp = "from=ios";

  /// <summary>The web: a plain link in a new tab.</summary>
  public bool InNewTab => open is null;

  /// <summary>Where <paramref name="href"/> points: an absolute address as it is, a site path at the site's address.</summary>
  public Uri Resolve(string href, NavigationManager navigation) => new(site ?? new Uri(navigation.BaseUri), href);

  /// <summary>
  /// The address <c>Components/ExternalLink</c> opens: <see cref="Resolve"/>'s, and from the app (a host with an opener)
  /// a site path also carries <see cref="FromApp"/>. Not for a link the player shares (the lobby's invite).
  /// </summary>
  public Uri ToOpen(string href, NavigationManager navigation)
  {
    var address = Resolve(href, navigation);
    if (open is null || Uri.IsWellFormedUriString(href, UriKind.Absolute))
      return address;
    var marked = new UriBuilder(address);
    marked.Query = marked.Query.Length > 1 ? $"{marked.Query[1..]}&{FromApp}" : FromApp;
    return marked.Uri;
  }

  /// <summary>Whether <paramref name="address"/> is a site page the app opened (<see cref="FromApp"/> in its query).</summary>
  public static bool OpenedByApp(string address) =>
    Uri.TryCreate(address, UriKind.Absolute, out var uri)
    && uri.Query.TrimStart('?').Split('&').Contains(FromApp, StringComparer.OrdinalIgnoreCase);

  /// <summary>Hands <paramref name="address"/> to the host's opener; the web never calls this.</summary>
  public Task OpenAsync(Uri address) => open is null ? Task.CompletedTask : open(address);
}
