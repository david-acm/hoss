namespace Hoss.Ui.Theme;

/// <summary>
/// How the table moves: durations and easings, per theme (wood calm and weighty, neon snappier), like the
/// palette's colours. Each token reaches scoped CSS as <c>--hoss-motion-{kebab-name}</c>; components never
/// write a time or a curve of their own, and every animation has a reduced-motion version beside it.
/// </summary>
public sealed record HossMotion
{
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

  /// <summary>Things arriving: fast start, soft landing.</summary>
  public required string EaseOut { get; init; }

  /// <summary>Things leaving: slow start, quick exit.</summary>
  public required string EaseIn { get; init; }

  /// <summary>Pops: a little overshoot (more on neon).</summary>
  public required string EaseSpring { get; init; }

  /// <summary>The glow at the peak of a pop (text-shadow): a soft drop on wood, a neon flare.</summary>
  public required string Flare { get; init; }
}
