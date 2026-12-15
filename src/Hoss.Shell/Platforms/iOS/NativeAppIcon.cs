using Hoss.Shell.Diagnostics;
using Hoss.Ui.Theme;
using Microsoft.Extensions.Logging;
using UIKit;

namespace Hoss.Shell;

/// <summary>
/// The app's icon for the season, as iOS alternate icons: the Christmas icon (AppIconChristmas, Hoss.Shell.csproj's
/// AlternateAppIcon) in season with the Christmas flag on, the primary icon otherwise. Hoss.Ui's <see cref="SeasonIcons"/>
/// decides; this only asks UIKit, and only when the icon shown is not the one wanted, since iOS shows the player a notice
/// each time an app changes its icon. Called when the app becomes active (launch and every return) and when the feature
/// flags change; on the main thread, as UIKit wants.
/// </summary>
internal static class NativeAppIcon
{
  public static void Follow(SeasonIcons icons) => MainThread.BeginInvokeOnMainThread(() =>
  {
    var app = UIApplication.SharedApplication;
    if (!app.SupportsAlternateIcons || !icons.NeedsSwitch(app.AlternateIconName, out var target))
      return;
    app.SetAlternateIconName(target, error =>
    {
      if (error is not null)
        DeviceLog.Write(LogLevel.Warning, $"app icon: could not switch to {target ?? "the primary icon"}: {error.LocalizedDescription}");
    });
  });
}
