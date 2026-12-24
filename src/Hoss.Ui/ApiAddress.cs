namespace Hoss.Ui;

/// <summary>
/// Where the Hoss API and its hub live (docs/decisions/0008-shared-contracts.md): the host's own setting, the same for
/// every page. The web host serves the API itself and registers its own address (<c>Hoss.Web/HostApiAddress</c>); a host
/// that is not the API server (the iOS app) passes the server's to <see cref="HossUi.AddHossUi"/>. The addresses a player
/// sees or shares are <see cref="ExternalLinks"/>'.
/// </summary>
public sealed record ApiAddress
{
  /// <param name="address">The API server's absolute address.</param>
  public ApiAddress(Uri address)
  {
    if (!address.IsAbsoluteUri)
      throw new ArgumentException("The API address must be absolute.", nameof(address));
    // A base address ends in a slash, or "api/games" would replace its last segment instead of following it.
    Base = address.AbsolutePath.EndsWith('/') ? address : new Uri(address + "/");
  }

  /// <summary>The base address the API calls, the connection check and the hub URL are resolved against.</summary>
  public Uri Base { get; }
}
