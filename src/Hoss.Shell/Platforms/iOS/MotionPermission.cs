using Foundation;
using Hoss.Shell.Diagnostics;
using Microsoft.Extensions.Logging;
using WebKit;

namespace Hoss.Shell;

/// <summary>
/// Lets the page read the phone's tilt with no prompt: in season the landing page's and the lobby's snow leans with it
/// (Hoss.Ui's wwwroot/hoss-snow.js). The tilt never leaves the device (docs/privacy-inventory.md).
///
/// Two things in WebKit decide it. A page reads deviceorientation only after DeviceOrientationEvent.requestPermission(),
/// and WebKit asks the web view's UI delegate only when that call is made during a user gesture (WebCore's
/// DeviceOrientationAndMotionAccessController: mayPrompt is UserGestureIndicator::processingUserGesture; without one the
/// promise rejects and nobody is asked). Without a delegate that answers, iOS shows its own prompt, with the page's origin
/// ("0.0.0.0" in the app).
///
/// So <see cref="Install"/> makes this the web view's UI delegate, answering the question with Grant. MAUI sets its own
/// UI delegate (an internal, sealed WebViewUIDelegate that shows the page's alert and confirm panels) when it creates the
/// web view's manager, after BlazorWebViewInitialized (MAUI 10: IOSWebViewManager.InitializeWebView, from the HostPage and
/// RootComponents mappers): MauiProgram installs this after those mappers (#213), and it keeps MAUI's delegate and hands
/// it the alert and confirm panels. And <see cref="AskAsync"/> asks for the page from the app: WKWebView's
/// evaluateJavaScript runs as a user gesture (forceUserGesture), so WebKit asks this delegate, the page reads the tilt and
/// no tap is needed. Hoss.Ui's snow calls it as it starts (HossUi's MotionAccess). WebKit keeps the answer for the app's
/// origin while the app runs, so a reloaded page reads the tilt too.
/// </summary>
internal sealed class MotionPermission(WKUIDelegate? maui) : WKUIDelegate
{
  /// <summary>Logged once this answers the web view's motion question; CI's "iOS app renders" shows it.</summary>
  public const string Installed = "motion: the app answers the web view's motion question";

  /// <summary>Logged when the page may read the tilt; CI's "iOS app renders" waits for it (ios-render-check.sh).</summary>
  public const string Granted = "motion: the page reads the tilt (granted)";

  // The body of an async function (callAsyncJavaScript): its answer is the promise's.
  private const string Ask = """
    if (typeof DeviceOrientationEvent === 'undefined' || typeof DeviceOrientationEvent.requestPermission !== 'function')
      return 'no question';
    return await DeviceOrientationEvent.requestPermission();
    """;

  private static WeakReference<WKWebView>? _webView;

  /// <summary>Makes this the web view's UI delegate, keeping the one MAUI set; once is enough.</summary>
  public static void Install(WKWebView webView)
  {
    _webView = new WeakReference<WKWebView>(webView);
    var current = webView.WeakUIDelegate;
    if (current is MotionPermission)
      return;
    webView.UIDelegate = new MotionPermission(current as WKUIDelegate);
    DeviceLog.Write(LogLevel.Information, $"{Installed} (keeping {current?.GetType().Name ?? "no delegate"})");
  }

  /// <summary>Asks for the page, as a user gesture, so it reads the tilt with no tap and no prompt.</summary>
  public static Task AskAsync() => Microsoft.Maui.ApplicationModel.MainThread.InvokeOnMainThreadAsync(AskOnMainThreadAsync);

  private static async Task AskOnMainThreadAsync()
  {
    if (_webView is null || !_webView.TryGetTarget(out var webView))
      return;
    try
    {
      // callAsyncJavaScript, like evaluateJavaScript, runs as a user gesture (WKWebView.mm: forceUserGesture:YES).
      var state = await webView.CallAsyncJavaScriptAsync(Ask, null, null, WKContentWorld.Page);
      DeviceLog.Write(LogLevel.Information, state?.ToString() == "granted" ? Granted : $"motion: the page may not read the tilt ({state})");
    }
    catch (NSErrorException ex)
    {
      DeviceLog.Write(LogLevel.Warning, $"motion: asking for the page failed: {ex.Message}");
    }
  }

  public override void RequestDeviceOrientationAndMotionPermission(WKWebView webView, WKSecurityOrigin origin, WKFrameInfo frame,
    Action<WKPermissionDecision> decisionHandler) => decisionHandler(WKPermissionDecision.Grant);

  // The page's alert() and confirm() as MAUI shows them. Hoss uses neither today (its questions are its own sheets, like
  // LeaveConfirm); with no delegate method WebKit would answer them silently. prompt() is not kept: MAUI binds it by an
  // export on its internal type, and Hoss never calls it (WebKit then answers null).
  public override void RunJavaScriptAlertPanel(WKWebView webView, string message, WKFrameInfo frame, Action completionHandler)
  {
    if (maui is null)
      completionHandler();
    else
      maui.RunJavaScriptAlertPanel(webView, message, frame, completionHandler);
  }

  public override void RunJavaScriptConfirmPanel(WKWebView webView, string message, WKFrameInfo frame, Action<bool> completionHandler)
  {
    if (maui is null)
      completionHandler(false);
    else
      maui.RunJavaScriptConfirmPanel(webView, message, frame, completionHandler);
  }
}
