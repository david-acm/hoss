namespace Hoss.Features.Bots;

/// <summary>
/// The bots' thinking time's only randomness, injected into <see cref="BotDriverHandler"/> (never a decider).
/// Production uses <see cref="Random.Shared"/>; a seeded <see cref="Random"/> makes it deterministic.
/// </summary>
public sealed class BotPace(Random random)
{
  /// <summary>
  /// A wait drawn uniformly from [<paramref name="min"/>, <paramref name="max"/>]. A range of one value (or an
  /// inverted one) is <paramref name="min"/>, without a draw.
  /// </summary>
  public TimeSpan Between(TimeSpan min, TimeSpan max) =>
    max <= min ? min : min + TimeSpan.FromTicks(random.NextInt64(max.Ticks - min.Ticks + 1));
}
