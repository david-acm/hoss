using Hoss.Domain;

namespace Hoss.Features.DealHand;

public static class DealHandDecider
{
  public static IReadOnlyList<object> Decide(DealHand command, IReadOnlyList<Card> shuffledDeck, HossGame state) =>
    throw new NotImplementedException();
}
