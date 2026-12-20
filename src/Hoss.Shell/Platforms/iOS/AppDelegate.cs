using Foundation;

namespace Hoss.Shell;

[Register("AppDelegate")]
public class AppDelegate : MauiUIApplicationDelegate
{
  protected override MauiApp CreateMauiApp()
  {
    // Before the web view exists: its sounds follow the silent switch and mix with the player's music (AmbientAudio).
    AmbientAudio.Use();
    return MauiProgram.CreateMauiApp();
  }
}
