using System.Diagnostics.CodeAnalysis;
using Hoss.Shell.Diagnostics;
using Hoss.Ui;
using Microsoft.AspNetCore.Components.Web;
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
      // Edge to edge: the page lays itself out under the bars and keeps clear of them with env(safe-area-inset-*)
      // (viewport-fit=cover). Without this the scroll view also insets its content by the safe area, which pushes
      // the page down and lets it scroll by the height of the bars.
      e.WebView.ScrollView.ContentInsetAdjustmentBehavior = UIKit.UIScrollViewContentInsetAdjustmentBehavior.Never;
      // The season's snow leans with the phone's tilt: the app answers the web view's motion question (MotionPermission).
      MotionPermission.Allow(e.WebView);
      if (RenderProbe.Enabled)
        RenderProbe.Start(e.WebView, Dispatcher);
    };
  }
}
