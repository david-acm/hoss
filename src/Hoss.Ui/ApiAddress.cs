using Microsoft.AspNetCore.Components;

namespace Hoss.Ui;

/// <summary>
/// Where the Hoss API and its hub live (docs/decisions/0008-shared-contracts.md). Unset, it is the page's own origin:
/// the web host serves the pages, the API and the hub together. A host that is not the API server (the iOS app, whose
/// pages come from <c>app://</c>) sets it to the server's address.
/// </summary>
public sealed record ApiAddress
{
  /// <param name="configured">The API server's absolute address, or null for the page's own origin.</param>
  public ApiAddress(Uri? configured)
  {
    if (configured is { IsAbsoluteUri: false })
      throw new ArgumentException("The API address must be absolute.", nameof(configured));
    // A base address ends in a slash, or "api/games" would replace its last segment instead of following it.
    Configured = configured is null || configured.AbsolutePath.EndsWith('/') ? configured : new Uri(configured + "/");
  }

  /// <summary>The page's own origin: the web host.</summary>
  public static ApiAddress SameOrigin { get; } = new((Uri?)null);

  public Uri? Configured { get; }

  /// <summary>The base address the API calls and the hub URL are resolved against.</summary>
  public Uri For(NavigationManager navigation) => Configured ?? new Uri(navigation.BaseUri);
}
