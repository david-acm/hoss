using Hoss.Ui;

namespace Hoss.Shell;

public partial class App : Application
{
  private readonly FeatureFetch _features;

  public App(FeatureFetch features)
  {
    _features = features;
    InitializeComponent();
  }

  protected override Window CreateWindow(IActivationState? activationState)
  {
    var window = new Window(new MainPage()) { Title = "Hoss" };
    // Back in the foreground: read the feature flags again (docs/feature-flags.md); launch reads them anyway.
    window.Resumed += (_, _) => _features.Request();
    return window;
  }
}
