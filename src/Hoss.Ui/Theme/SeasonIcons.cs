using Hoss.Features.GetFeatures;

namespace Hoss.Ui.Theme;

/// <summary>
/// One look of the app icon: the web page's icon links (paths under the host's <c>wwwroot</c>, rendered by
/// <c>assets/logo/render.js</c>) and, for the iOS app, the alternate icon's name (null: the primary icon; the alternate
/// is <c>Platforms/iOS/Resources/Seasonal.xcassets</c> in Hoss.Shell, declared by its <c>AlternateAppIcon</c>).
/// </summary>
public sealed record IconSet(string Favicon, string Png32, string AppleTouch, string? IosName)
{
  /// <summary>The Iron Marker icon, the rest of the year.</summary>
  public static IconSet Standard { get; } = new("icons/favicon.svg", "icons/favicon-32.png", "icons/apple-touch-icon.png", null);

  /// <summary>The same plaque with snow on its top edge and a sprig of holly.</summary>
  public static IconSet Christmas { get; } = new("icons/christmas/favicon.svg", "icons/christmas/favicon-32.png",
    "icons/christmas/apple-touch-icon.png", "AppIconChristmas");

  /// <summary>The icon a season wears.</summary>
  public static IconSet For(Season season) => season == Season.Christmas ? Christmas : Standard;
}

/// <summary>
/// Which icon to show now, decided like the rest of the Christmas layer (HossThemeProvider): the season on the
/// <see cref="SeasonCalendar"/> with the Christmas flag on, the standard icon otherwise. The web page's head links it
/// (<c>Layout/IconLinks</c>); the iOS app asks <see cref="NeedsSwitch"/> at launch, on resume and when the flags change.
/// </summary>
public sealed class SeasonIcons(SeasonCalendar calendar, FeatureFlags flags)
{
  /// <summary>The icon to show now.</summary>
  public IconSet Now => IconSet.For(flags.IsOn(HossFeatures.Christmas) ? calendar.Today : Season.None);

  /// <summary>
  /// Whether an app showing the alternate icon <paramref name="current"/> (null: the primary one) should switch, and to
  /// what (<paramref name="target"/>, null: back to the primary icon). False when it already shows the one wanted: iOS
  /// tells the player every time an app changes its icon.
  /// </summary>
  public bool NeedsSwitch(string? current, out string? target)
  {
    target = Now.IosName;
    return !string.Equals(current, target, StringComparison.Ordinal);
  }
}
