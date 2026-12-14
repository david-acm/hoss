using System.Globalization;

namespace Hoss.Ui.Theme;

/// <summary>
/// The table's one animation pace (the owner's decision, docs/ux-research.md): every theme's event motion runs at
/// <see cref="Table"/> times the durations it is designed with. The pace scales the duration tokens once, where the
/// registry builds a theme (<see cref="HossThemes"/>), so the CSS (<c>--hoss-motion-*</c>) and every C# timing read
/// from the same tokens (CardMotion's queue, the hand summary's wait, TableCues' taps) stay in step by construction.
/// Left alone: tap feedback (Quick), the reduced-motion fade (MotionCardFade), the ambient loops (Breathe, Twinkle),
/// the shouts' pop in and out (MotionReactionIn/Out: the out must stay within ReactionStage.Fade) and every easing.
/// </summary>
public static class MotionPace
{
  /// <summary>The pace of both themes: 1.2 times their designed durations.</summary>
  public const double Table = 1.2;

  /// <summary><paramref name="theme"/> with its event motion <paramref name="pace"/> times as long.</summary>
  public static HossTheme Paced(this HossTheme theme, double pace) => throw new NotImplementedException();
}
