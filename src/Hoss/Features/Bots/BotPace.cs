namespace Hoss.Features.Bots;

/// <summary>
/// The bots' thinking time's only randomness, injected into <see cref="BotDriverHandler"/> (never a decider).
/// Production uses <see cref="Random.Shared"/>; a seeded <see cref="Random"/> makes it deterministic.
/// </summary>
public sealed class BotPace(Random random)
{
  /// <summary>A wait drawn uniformly from [<paramref name="min"/>, <paramref name="max"/>].</summary>
  public TimeSpan Between(TimeSpan min, TimeSpan max) => throw new NotImplementedException(random.ToString());
}
