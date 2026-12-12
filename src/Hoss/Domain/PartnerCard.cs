namespace Hoss.Domain;

/// <summary>
/// The Hoss partner exchange (rule 8). The lone player asks either for "your best &lt;suit&gt;" or for
/// "your best card"; this returns the cards the partner may hand over.
/// </summary>
public static class PartnerCard
{
  /// <summary>
  /// With <paramref name="askedSuit"/> set: the single highest card of that suit by effective suit (so
  /// with trump asked the bars count as trump, and the left bar is never its printed suit). If the
  /// partner holds none of it, or with <paramref name="askedSuit"/> null ("your best card"), it is the
  /// partner's choice: any card in the hand.
  /// </summary>
  public static IReadOnlyList<Card> Allowed(IReadOnlyList<Card> hand, Suit trump, Suit? askedSuit)
  {
    if (askedSuit is not { } suit)
      return hand;

    var best = hand.Where(c => Trumps.EffectiveSuit(c, trump) == suit)
      .MaxBy(c => Trumps.Strength(c, trump));
    return best is null ? hand : [best];
  }
}
