using System.Reflection;
using Hoss.Ui;

namespace Hoss.Shell;

public static class MauiProgram
{
  public static MauiApp CreateMauiApp()
  {
    var builder = MauiApp.CreateBuilder();
    builder.UseMauiApp<App>();

    // The game is Hoss.Ui's Razor in a native web view (BlazorWebView). Its pages come from the app itself (app://), so
    // the API and the hub are on the Hoss server, and pages outside the game (privacy, support, GitHub) open in Safari.
    builder.Services.AddMauiBlazorWebView();
    builder.Services.AddHossUi(ServerAddress(), uri => Launcher.Default.OpenAsync(uri));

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
