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
  /// <summary>The pace of both themes: 1.3 times their designed durations (+8.3% over 1.2).</summary>
  public const double Table = 1.3;

  /// <summary><paramref name="theme"/> with its event motion <paramref name="pace"/> times as long.</summary>
  public static HossTheme Paced(this HossTheme theme, double pace)
  {
    if (Math.Abs(pace - 1) < 1e-9)
      return theme;

    string S(string token) => Scale(token, pace);
    var p = theme.Palette;
    var m = theme.Motion;
    return theme with
    {
      Pace = theme.Pace * pace,
      Palette = p with
      {
        MotionCardPlay = S(p.MotionCardPlay),
        MotionCardStagger = S(p.MotionCardStagger),
        MotionTrickHold = S(p.MotionTrickHold),
        MotionTrickCollect = S(p.MotionTrickCollect),
        MotionTrickTick = S(p.MotionTrickTick),
        MotionHandClose = S(p.MotionHandClose),
        MotionSlamImpact = S(p.MotionSlamImpact),
      },
      Motion = m with
      {
        Move = S(m.Move),
        Deal = S(m.Deal),
        DealStep = S(m.DealStep),
        Scene = S(m.Scene),
        Enter = S(m.Enter),
        Pop = S(m.Pop),
        PopBig = S(m.PopBig),
        Count = S(m.Count),
      },
    };
  }

  /// <summary>A duration token at <paramref name="pace"/>, in whole milliseconds: "420ms" × 1.2 → "504ms".</summary>
  private static string Scale(string token, double pace) =>
    $"{Math.Round(Milliseconds(token) * pace).ToString(CultureInfo.InvariantCulture)}ms";

  private static double Milliseconds(string token) => token.EndsWith("ms", StringComparison.Ordinal)
    ? double.Parse(token[..^2], CultureInfo.InvariantCulture)
    : throw new FormatException($"A motion duration is written in ms: '{token}'.");
}
