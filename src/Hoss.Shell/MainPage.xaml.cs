using Hoss.Shell.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Hoss.Shell;

public partial class MainPage : ContentPage
{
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
