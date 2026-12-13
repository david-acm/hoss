using System.Diagnostics.CodeAnalysis;
using Hoss.Shell.Diagnostics;
using Hoss.Ui;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging;

namespace Hoss.Shell;

public partial class MainPage : ContentPage
{
  // The root components named in MainPage.xaml are created by reflection (ActivatorUtilities), which the linker can't
  // see: in the Release build it trimmed HeadOutlet's constructor out of Microsoft.AspNetCore.Components.Web, the first
  // render threw CtorNotLocated, and the app showed only its brown ground (#17). Keep their constructors.
  [DynamicDependency(DynamicallyAccessedMemberTypes.PublicConstructors, typeof(HeadOutlet))]
  [DynamicDependency(DynamicallyAccessedMemberTypes.PublicConstructors, typeof(Routes))]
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
      if (RenderProbe.Enabled)
        RenderProbe.Start(e.WebView, Dispatcher);
    };
  }
}
