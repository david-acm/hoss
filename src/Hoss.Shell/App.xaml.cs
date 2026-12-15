using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.Ui.Theme;

namespace Hoss.Shell;

public partial class App : Application
{
  private readonly FeatureFetch _features;
  private readonly SeasonIcons _icons;

  public App(FeatureFetch features, FeatureFlags flags, SeasonIcons icons)
  {
    _features = features;
    _icons = icons;
    // The Christmas flag read from the server (FeatureFlagsKeeper) can switch the icon back, or on.
    flags.Changed += () => NativeAppIcon.Follow(_icons);
    InitializeComponent();
  }

  protected override Window CreateWindow(IActivationState? activationState)
  {
    var window = new Window(new MainPage()) { Title = "Hoss" };
    // Back in the foreground: read the feature flags again (docs/feature-flags.md); launch reads them anyway. And check
    // the web view still has its page: after a long pause iOS may have ended its process (MainPage.CheckAfterPauseAsync).
    window.Resumed += async (_, _) =>
    {
      _features.Request();
      if (window.Page is MainPage page)
        await page.CheckAfterPauseAsync();
    };
    // Active (launch and every return): the icon for the season (NativeAppIcon switches only when it differs).
    window.Activated += (_, _) => NativeAppIcon.Follow(_icons);
    return window;
  }
}
