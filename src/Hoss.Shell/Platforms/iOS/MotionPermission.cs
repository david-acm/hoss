using Hoss.Shell.Diagnostics;
using Microsoft.Extensions.Logging;
using WebKit;

namespace Hoss.Shell;

/// <summary>
/// Answers the web view's motion and orientation question for the app: in season the landing page's and the lobby's
/// snow leans with the phone's tilt (Hoss.Ui's wwwroot/hoss-snow.js), and since iOS 13 a page reads deviceorientation only
/// after DeviceOrientationEvent.requestPermission(). WKWebView asks its UI delegate (iOS 15+); without one it shows the
/// system prompt with the page's origin, which in the app is the meaningless "0.0.0.0". The tilt never leaves the device,
/// so the app grants it without a prompt (docs/privacy-inventory.md). Set only when the web view has no UI delegate of its
/// own, so nothing MAUI set is replaced; otherwise the system's prompt stays.
/// </summary>
internal sealed class MotionPermission : WKUIDelegate
{
  public static void Allow(WKWebView webView)
  {
    if (webView.WeakUIDelegate is { } existing)
    {
      DeviceLog.Write(LogLevel.Information, $"motion: the web view already has a UI delegate ({existing.GetType().Name}); iOS asks");
      return;
    }

    webView.UIDelegate = new MotionPermission();
    DeviceLog.Write(LogLevel.Debug, "motion: the app answers the web view's motion question");
  }

  public override void RequestDeviceOrientationAndMotionPermission(WKWebView webView, WKSecurityOrigin origin, WKFrameInfo frame,
    Action<WKPermissionDecision> decisionHandler) => decisionHandler(WKPermissionDecision.Grant);
}
