namespace Hoss.Domain;

/// <summary>The Hoss deck: one of each of the 6 ranks (9–A) in each of the 4 suits — 24 cards.</summary>
public static class Deck
{
  public const int Size = 24;

  /// <summary>Every card once, in a fixed order (suit, then rank). Shuffling is the dealer's seam, not the deck's.</summary>
  public static IReadOnlyList<Card> All { get; } =
    [.. from suit in Enum.GetValues<Suit>() from rank in Enum.GetValues<Rank>() select new Card(rank, suit)];
}
