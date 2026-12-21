using Hoss.Features.GetFeatures;
using Hoss.Shell.Diagnostics;
using Hoss.Ui;
using Hoss.Ui.Theme;
using Microsoft.Extensions.Logging;

namespace Hoss.Shell;

public partial class App : Application
{
  private readonly FeatureFetch _features;
  private readonly AppVersionCheck _versionCheck;
  private readonly SeasonIcons _icons;
  private string? _pendingGameRoute;

  public App(FeatureFetch features, AppVersionCheck versionCheck, FeatureFlags flags, SeasonIcons icons)
  {
    _features = features;
    _versionCheck = versionCheck;
    _icons = icons;
    // The Christmas flag read from the server (FeatureFlagsKeeper) can switch the icon back, or on.
    flags.Changed += () => NativeAppIcon.Follow(_icons);
    InitializeComponent();
  }

  protected override Window CreateWindow(IActivationState? activationState)
  {
    var page = new MainPage();
    var pendingGameRoute = UniversalLinkActivity.TakePendingRoute();
    pendingGameRoute ??= _pendingGameRoute;
    if (pendingGameRoute is not null)
      page.StartAt(pendingGameRoute);

    _pendingGameRoute = null;
    var window = new Window(page) { Title = "Hoss" };
    // Back in the foreground: read the feature flags again (docs/feature-flags.md); launch reads them anyway. And check
    // the web view still has its page: after a long pause iOS may have ended its process (MainPage.CheckAfterPauseAsync).
    window.Resumed += async (_, _) =>
    {
      _features.Request();
      _versionCheck.Request();
      if (window.Page is MainPage page)
        await page.CheckAfterPauseAsync();
    };
    // Active (launch and every return): the icon for the season (NativeAppIcon switches only when it differs).
    window.Activated += (_, _) => NativeAppIcon.Follow(_icons);
    return window;
  }

  internal static bool ReceiveUniversalLink(Uri uri)
  {
    var route = GameLink.Route(uri);
    if (route is null)
      return false;

    if (Current is App app)
      app.SendOnAppLinkRequestReceived(uri);
    else
      UniversalLinkActivity.Queue(route);

    return true;
  }

  protected override async void OnAppLinkRequestReceived(Uri uri)
  {
    base.OnAppLinkRequestReceived(uri);

    var route = GameLink.Route(uri);
    if (route is null)
      return;

    var window = Windows.FirstOrDefault();
    if (window?.Page is not MainPage page)
    {
      _pendingGameRoute = route;
      return;
    }

    try
    {
      if (!await page.NavigateToGameAsync(route))
      {
        DeviceLog.Write(LogLevel.Warning, "Universal Link arrived before the game page was ready; reopening the web view");
        var replacement = new MainPage();
        replacement.StartAt(route);
        window.Page = replacement;
      }
    }
    catch (Exception ex)
    {
      DeviceLog.Write(LogLevel.Error, $"Could not open Universal Link ({ex.Message})");
    }
  }
}
