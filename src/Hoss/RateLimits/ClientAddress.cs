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

  /// <summary>The header the ingress appends the caller's address to.</summary>
  public const string ForwardedFor = "X-Forwarded-For";

  public static string Of(HttpContext context)
  {
    var forwarded = context.Request.Headers[ForwardedFor];
    for (var header = forwarded.Count - 1; header >= 0; header--)
    {
      var last = forwarded[header]?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) is [.., var entry] ? entry : null;
      if (last is not null)
        return last;
    }

    return context.Connection.RemoteIpAddress?.ToString() ?? Unknown;
  }
}
