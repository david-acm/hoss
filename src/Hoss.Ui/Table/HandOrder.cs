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

  /// <summary>
  /// The hand as the player arranged it (<paramref name="order"/>), or the automatic order without one. A card that has left
  /// the hand is skipped, the rest keeping their places; one that came since (the Hoss swap's) joins at the right end.
  /// </summary>
  public static IReadOnlyList<Card> Arrange(IEnumerable<Card> cards, Suit? trump, IReadOnlyList<Card>? order)
  {
    var automatic = Sort(cards, trump);
    return order is null ? automatic : [.. order.Where(automatic.Contains).Distinct(), .. automatic.Where(c => !order.Contains(c))];
  }

  /// <summary>Whether <paramref name="order"/> shows the hand just as the automatic order does: nothing to reset.</summary>
  public static bool IsAutomatic(IReadOnlyList<Card> cards, Suit? trump, IReadOnlyList<Card>? order) =>
    order is null || Arrange(cards, trump, order).SequenceEqual(Sort(cards, trump));

  /// <summary><paramref name="shown"/> with <paramref name="card"/> at <paramref name="place"/> (0 = the left end).</summary>
  public static IReadOnlyList<Card> Move(IReadOnlyList<Card> shown, Card card, int place)
  {
    if (!shown.Contains(card))
      return shown;
    var moved = shown.Where(c => c != card).ToList();
    moved.Insert(Math.Clamp(place, 0, moved.Count), card);
    return moved;
  }

  /// <summary>The non-trump suits keep the alternating order, starting after the trump suit.</summary>
  private static int GroupAfter(Suit suit, Suit trump) =>
    (Array.IndexOf(SuitOrder, suit) - Array.IndexOf(SuitOrder, trump) + SuitOrder.Length) % SuitOrder.Length;
}
