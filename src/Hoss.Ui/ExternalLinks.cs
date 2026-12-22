using Microsoft.AspNetCore.Components;

namespace Hoss.Ui;

/// <summary>
/// How the UI opens a page outside the game: GitHub, and the privacy policy and support when opened from the table
/// (docs/decisions/0008-shared-contracts.md). On the web the browser does it, in a new tab. A host with no tabs (the iOS
/// app's web view) passes <paramref name="open"/>, which takes the page to the system browser at the site's own address.
/// Rendered by <c>Components/ExternalLink</c>.
/// </summary>
public sealed class ExternalLinks(ApiAddress api, Func<Uri, Task>? open = null)
{
  /// <summary>The web: a plain link in a new tab.</summary>
  public bool InNewTab => open is null;

  /// <summary>Where <paramref name="href"/> points: an absolute address as it is, a site path at the site's address.</summary>
  public Uri Resolve(string href, NavigationManager navigation) => new(api.For(navigation), href);

  /// <summary>Whether <paramref name="address"/> was opened by the iOS app (from=ios): stub.</summary>
  public static bool OpenedByApp(string address) => throw new NotImplementedException();

  /// <summary>Hands <paramref name="address"/> to the host's opener; the web never calls this.</summary>
  public Task OpenAsync(Uri address) => open is null ? Task.CompletedTask : open(address);
}
