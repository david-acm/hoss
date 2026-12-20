using System.Diagnostics.CodeAnalysis;
using Hoss.Shell.Diagnostics;
using Hoss.Ui;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hoss.Shell;

public partial class MainPage : ContentPage
{
  const DynamicallyAccessedMemberTypes Component = DynamicallyAccessedMemberTypes.PublicConstructors
    | DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.NonPublicProperties;

  // Release builds are trimmed, and Blazor creates the root components in MainPage.xaml (Routes, HeadOutlet) by
  // reflection: their constructors and their [Inject]/[Parameter] properties. Nothing tells the trimmer so, and it
  // removed HeadOutlet's constructor: Blazor failed to attach ("CtorNotLocated, HeadOutlet") and the app opened to an
  // empty page. Debug builds aren't trimmed, so only Release (TestFlight) showed it. Keep what Blazor asks of any
  // component (Blazor's DynamicallyAccessedMembers for component types). CI's "iOS app renders" (ios-shell.yml) runs
  // the trimmed build on a simulator and fails if the landing page doesn't show.
  private WebKit.WKWebView? _webView;

  [DynamicDependency(Component, typeof(Routes))]
  [DynamicDependency(Component, typeof(HeadOutlet))]
  public MainPage()
  {
    InitializeComponent();

    // What the web view does at startup, in the device log (DeviceLog): an empty screen then says how far it got.
    blazorWebView.BlazorWebViewInitializing += (_, e) =>
    {
      DeviceLog.Write(LogLevel.Information, "web view initializing");
      if (RenderProbe.Enabled)
        RenderProbe.Prepare(e);
    };
    blazorWebView.BlazorWebViewInitialized += (_, e) =>
    {
      DeviceLog.Write(LogLevel.Information, "web view initialized");
      _webView = e.WebView;
      // Edge to edge: the page lays itself out under the bars and keeps clear of them with env(safe-area-inset-*)
      // (viewport-fit=cover). Without this the scroll view also insets its content by the safe area, which pushes
      // the page down and lets it scroll by the height of the bars.
      e.WebView.ScrollView.ContentInsetAdjustmentBehavior = UIKit.UIScrollViewContentInsetAdjustmentBehavior.Never;
      if (RenderProbe.Enabled)
        RenderProbe.Start(e.WebView, Dispatcher);
    };
  }

  internal void StartAt(string path) => blazorWebView.StartPath = path;

  internal Task<bool> NavigateToGameAsync(string path) =>
    blazorWebView.TryDispatchAsync(services =>
      services.GetRequiredService<NavigationManager>().NavigateTo(path, replace: true));

  /// <summary>
  /// Back in the foreground (App: Window.Resumed): asks the page for one value, and reloads the web view when it gives
  /// none. While the app was paused iOS may have ended the web view's process (#211); WebKit then loads the page again
  /// itself once the app is visible, but not when it did so within the last half minute, and a page whose process is
  /// gone answers nothing. The reloaded page starts the game again, back at the table it showed. A page that answers
  /// but whose game has stopped is left to its own ErrorCard script (Hoss.Ui's Layout/ErrorCard.razor.js).
  /// </summary>
  internal async Task CheckAfterPauseAsync()
  {
    if (_webView is not { } webView)
      return;
    try
    {
      await webView.EvaluateJavaScriptAsync(new Foundation.NSString("document.readyState"));
    }
    catch (Exception ex)
    {
      DeviceLog.Write(LogLevel.Warning, $"web view: no answer after the pause ({ex.Message}); reloading the page");
      webView.Reload();
    }
  }
}
