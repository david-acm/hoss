namespace Hoss.Shell;

public static class MauiProgram
{
  public static MauiApp CreateMauiApp()
  {
    var builder = MauiApp.CreateBuilder();
    builder.UseMauiApp<App>();

    // The UI is Razor in a native web view (BlazorWebView). Today one placeholder screen; the game's components come
    // from Hoss.Ui later (docs/ios-release.md#next-the-game-screens).
    builder.Services.AddMauiBlazorWebView();

#if DEBUG
    // Debug builds only: lets Safari's Web Inspector attach to the web view. Store builds stay closed.
    builder.Services.AddBlazorWebViewDeveloperTools();
#endif

    return builder.Build();
  }
}
