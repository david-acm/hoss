using Hoss.Domain;

namespace Hoss.Features.DealHand;

/// <summary>
/// The deal's only randomness, injected into the DealHand endpoint (never the decider). Production uses
/// <see cref="Random.Shared"/>; a seeded <see cref="Random"/> makes it deterministic.
/// </summary>
public sealed class Shuffler(Random random)
{
  public IReadOnlyList<Card> Shuffle(IReadOnlyList<Card> cards) => random is null ? cards : throw new NotImplementedException();
}
