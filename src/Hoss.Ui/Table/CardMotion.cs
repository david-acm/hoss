using Hoss.Ui.Theme;

namespace Hoss.Ui.Table;

/// <summary>The card-motion timings of a theme.</summary>
public sealed record CardMotion(TimeSpan Play, TimeSpan Stagger, TimeSpan Hold, TimeSpan Collect)
{
  public static CardMotion For(HossPalette palette) => throw new NotImplementedException();
}
