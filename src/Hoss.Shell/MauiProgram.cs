using System.Reflection;
using Hoss.Shell.Diagnostics;
using Hoss.Ui;
using Microsoft.Extensions.Logging;

namespace Hoss.Shell;

public static class MauiProgram
{
  public static MauiApp CreateMauiApp()
  {
    // Startup failures and render exceptions go to the device console (Diagnostics/DeviceLog), never only to a blank
    // screen.
    DeviceLog.CatchUnhandled();
    try
    {
      return Build();
    }
    catch (Exception ex)
    {
      DeviceLog.Write(LogLevel.Critical, $"The app failed to start: {ex}");
      throw;
    }
  }

  private static MauiApp Build()
  {
    var builder = MauiApp.CreateBuilder();
    builder.UseMauiApp<App>();

    var level = DeviceLog.Level();
    builder.Logging.SetMinimumLevel(level);
    builder.Logging.AddProvider(new DeviceLogProvider(level));

    // The game is Hoss.Ui's Razor in a native web view (BlazorWebView). Its pages come from the app itself (app://), so
    // the API and the hub are on the Hoss server, and pages outside the game (privacy, support, GitHub) open in Safari.
    // The lobby's INVITE opens the iOS share sheet: WKWebView has no navigator.share. The table's vibrations, which
    // WKWebView can't play either (no navigator.vibrate), are UIKit haptics (NativeHaptics). The feature flags are read
    // from the server at launch and when the app comes back to the foreground (App: Window.Resumed).
    builder.Services.AddMauiBlazorWebView();
    builder.Services.AddHossUi(ServerAddress(), uri => Launcher.Default.OpenAsync(uri),
      share: (link, title) => Microsoft.Maui.ApplicationModel.DataTransfer.Share.Default.RequestAsync(
        new Microsoft.Maui.ApplicationModel.DataTransfer.ShareTextRequest { Uri = link.ToString(), Title = title }),
      haptic: NativeHaptics.PlayAsync,
      featuresFromApi: true);   // the feature flags come from the server's GET /api/features (docs/feature-flags.md)

#if DEBUG
    // Debug builds only: lets Safari's Web Inspector attach to the web view. Store builds stay closed.
    builder.Services.AddBlazorWebViewDeveloperTools();
#endif

    return builder.Build();
  }

  /// <summary>The Hoss server, from the build (<c>HossApiAddress</c> in Hoss.Shell.csproj).</summary>
  internal static Uri ServerAddress() =>
    new(typeof(MauiProgram).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "HossApiAddress").Value!);
}
