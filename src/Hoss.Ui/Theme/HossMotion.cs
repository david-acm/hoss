namespace Hoss.Ui.Theme;

/// <summary>
/// How the table moves: durations and easings, per theme (wood calm and weighty, neon snappier), like the
/// palette's colours. Each token reaches scoped CSS as <c>--hoss-motion-{kebab-name}</c>; components never
/// write a time or a curve of their own, and every animation has a reduced-motion version beside it.
/// </summary>
public sealed record HossMotion
{
  /// <summary>
  /// Custom properties that animate as numbers (registered once, globally): <c>--hoss-count</c> carries a
  /// score counting up (CountUp draws it with a CSS counter).
  /// </summary>
  public const string Registrations = "@property --hoss-count { syntax: '<integer>'; inherits: true; initial-value: 0; }";

  /// <summary>Wood: calm and weighty — longer, softer landings, a small overshoot, no glow.</summary>
  public static HossMotion Calm { get; } = new()
  {
    Quick = "160ms",
    Move = "360ms",
    Deal = "320ms",
    DealStep = "38ms",
    Scene = "380ms",
    Enter = "440ms",
    Pop = "380ms",
    PopBig = "760ms",
    Count = "720ms",
    Breathe = "2400ms",
    Twinkle = "2400ms",
    Celebrate = "1800ms",
    EaseOut = "cubic-bezier(.2, .75, .25, 1)",
    EaseIn = "cubic-bezier(.5, 0, .75, .25)",
    EaseSpring = "cubic-bezier(.3, 1.35, .55, 1)",
    Flare = "0 2px 0 #00000059",
  };

  /// <summary>Neon: snappier — shorter, a bigger overshoot and a glow at the peak of a pop.</summary>
  public static HossMotion Snappy { get; } = new()
  {
    Quick = "110ms",
    Move = "270ms",
    Deal = "240ms",
    DealStep = "30ms",
    Scene = "280ms",
    Enter = "320ms",
    Pop = "300ms",
    PopBig = "600ms",
    Count = "540ms",
    Breathe = "1500ms",
    Twinkle = "1600ms",
    Celebrate = "1500ms",
    EaseOut = "cubic-bezier(.16, 1, .3, 1)",
    EaseIn = "cubic-bezier(.6, 0, .9, .3)",
    EaseSpring = "cubic-bezier(.34, 1.7, .5, 1)",
    Flare = "0 0 10px currentColor, 0 0 26px currentColor",
  };

  /// <summary>Small state changes: a selected card lifting, a ring settling.</summary>
  public required string Quick { get; init; }

  /// <summary>One card moving across the table (250–450 ms).</summary>
  public required string Move { get; init; }

  /// <summary>One card's flight in the deal.</summary>
  public required string Deal { get; init; }

  /// <summary>Between one dealt card and the next (24 of them).</summary>
  public required string DealStep { get; init; }

  /// <summary>The felt and the action area changing stage (bidding → trump → exchange → play).</summary>
  public required string Scene { get; init; }

  /// <summary>A modal, sheet or the game-won screen coming in.</summary>
  public required string Enter { get; init; }

  /// <summary>A bid at its seat, the high bid, a score landing.</summary>
  public required string Pop { get; init; }

  /// <summary>A Hoss or Double Hoss swing landing on the score.</summary>
  public required string PopBig { get; init; }

  /// <summary>A score counting from its old value to its new one.</summary>
  public required string Count { get; init; }

  /// <summary>One slow breath of the your-turn cue.</summary>
  public required string Breathe { get; init; }

  /// <summary>One twinkle of the celebration stars.</summary>
  public required string Twinkle { get; init; }

  /// <summary>One special celebration (a big win, the game): hoss-celebrate.js scales its motion to this.</summary>
  public required string Celebrate { get; init; }

  /// <summary>Things arriving: fast start, soft landing.</summary>
  public required string EaseOut { get; init; }

  /// <summary>Things leaving: slow start, quick exit.</summary>
  public required string EaseIn { get; init; }

  /// <summary>Pops: a little overshoot (more on neon).</summary>
  public required string EaseSpring { get; init; }

  /// <summary>The glow at the peak of a pop (text-shadow): a soft drop on wood, a neon flare.</summary>
  public required string Flare { get; init; }
}
