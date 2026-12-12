using Hoss.Domain;

namespace Hoss.Features.DealHand;

/// <summary>
/// The deal's only randomness, injected into the DealHand endpoint (never the decider). Production uses
/// <see cref="Random.Shared"/>; a seeded <see cref="Random"/> makes it deterministic.
/// </summary>
public sealed class Shuffler(Random random)
{
  /// <summary>A shuffled copy (Fisher–Yates); the input is left as it was.</summary>
  public IReadOnlyList<Card> Shuffle(IReadOnlyList<Card> cards)
  {
    var shuffled = cards.ToArray();
    random.Shuffle(shuffled);
    return shuffled;
  }
}
