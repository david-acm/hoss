using Microsoft.AspNetCore.Http;

namespace Hoss.RateLimits;

/// <summary>
/// The caller's address as the Container Apps ingress saw it. The ingress appends the address it was called from to
/// <c>X-Forwarded-For</c>, so the last entry is the one nobody outside can forge (earlier entries are whatever the caller
/// sent). Without the header (local runs, tests), the connection's own address.
/// </summary>
public static class ClientAddress
{
  /// <summary>Stands for a request with no address at all.</summary>
  public const string Unknown = "unknown";

  public static string Of(HttpContext context) => throw new NotImplementedException();
}
