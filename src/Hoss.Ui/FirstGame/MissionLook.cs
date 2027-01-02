using Hoss.Ui.Theme;

namespace Hoss.Ui.FirstGame;

/// <summary>What the mission path and its rewards are drawn as (wwwroot/hoss-missions.js): each look of the table has its own.</summary>
public static class MissionLook
{
  /// <summary>A country road that ends at a barn, as in the country Hoss comes from.</summary>
  public const string Country = "country";

  /// <summary>A boulevard at night that ends at a casino.</summary>
  public const string Vegas = "vegas";

  public static string For(HossTheme theme) => theme.Name == HossThemes.Neon.Name ? Vegas : Country;
}
