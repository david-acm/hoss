using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>
/// The order a hand is shown in: once trump is named the trump group comes first, strongest first, with
/// both bars inside it (the left bar is a trump, whatever its printed suit); the other suits follow,
/// alternating colour, highest rank first. Before trump: suits alternating colour, highest first.
/// </summary>
public static class HandOrder
{
  // Alternating colours, so neighbouring groups never share one.
  private static readonly Suit[] SuitOrder = [Suit.Spades, Suit.Hearts, Suit.Clubs, Suit.Diamonds];

  public static IReadOnlyList<Card> Sort(IEnumerable<Card> cards, Suit? trump) =>
    trump is { } t
      ? [.. cards
          .OrderBy(c => Trumps.IsTrump(c, t) ? -1 : GroupAfter(c.Suit, t))
          .ThenByDescending(c => Trumps.Strength(c, t))]
      : [.. cards.OrderBy(c => Array.IndexOf(SuitOrder, c.Suit)).ThenByDescending(c => c.Rank)];

  /// <summary>The non-trump suits keep the alternating order, starting after the trump suit.</summary>
  private static int GroupAfter(Suit suit, Suit trump) =>
    (Array.IndexOf(SuitOrder, suit) - Array.IndexOf(SuitOrder, trump) + SuitOrder.Length) % SuitOrder.Length;
}
