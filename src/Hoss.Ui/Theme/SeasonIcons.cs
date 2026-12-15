using Hoss.Features.GetFeatures;

namespace Hoss.Ui.Theme;

/// <summary>
/// One look of the app icon: the web page's icon links (paths under the host's <c>wwwroot</c>) and, for the iOS app, the
/// alternate icon's name (null: the primary icon).
/// </summary>
public sealed record IconSet(string Favicon, string Png32, string AppleTouch, string? IosName)
{
  public static IconSet Standard => throw new NotImplementedException();

  public static IconSet Christmas => throw new NotImplementedException();

  public static IconSet For(Season season) => throw new NotImplementedException();
}

/// <summary>Which icon to show now: the season's, with the Christmas flag on; the standard one otherwise.</summary>
public sealed class SeasonIcons(SeasonCalendar calendar, FeatureFlags flags)
{
  public IconSet Now
  {
    get
    {
      _ = (calendar, flags);
      throw new NotImplementedException();
    }
  }

  public bool NeedsSwitch(string? current, out string? target) => throw new NotImplementedException();
}
