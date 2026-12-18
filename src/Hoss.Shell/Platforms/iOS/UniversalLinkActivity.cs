using Foundation;

namespace Hoss.Shell;

internal static class UniversalLinkActivity
{
  private static string? _pendingRoute;

  public static bool Receive(NSUserActivity activity)
  {
    var address = activity.WebPageUrl?.AbsoluteString;
    if (!Uri.TryCreate(address, UriKind.Absolute, out var uri))
      return false;

    return App.ReceiveUniversalLink(uri);
  }

  public static void Queue(string route) => _pendingRoute = route;

  public static string? TakePendingRoute()
  {
    var route = _pendingRoute;
    _pendingRoute = null;
    return route;
  }
}
