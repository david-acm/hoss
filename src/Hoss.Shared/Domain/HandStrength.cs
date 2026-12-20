namespace Hoss.Domain;

/// <summary>
/// How good a hand is for a given trump, as a sensible player reckons it at the table. Pure and rough on
/// purpose: card ordering comes from <see cref="Trumps"/>, the numbers are rules of thumb. The Medium bot bids by it
/// (Hoss/Domain/Bots/MediumBot), and Guided mode's bid hint shows it to the player (Hoss.Ui/Table/BidHint), so it lives
/// here, shared.
/// </summary>
public static class HandStrength
{
  /// <summary>Expected tricks per trump, strongest first: right bar, left bar, A, K, Q, 10, 9.</summary>
  private static readonly double[] TrumpValue = [1.0, 0.85, 0.7, 0.5, 0.35, 0.3, 0.25];

  private const double LengthBonus = 0.2;    // each trump past the second
  private const double SideAce = 0.7;
  private const double SideKingWithAce = 0.4;
  private const double GuardedKing = 0.2;
  private const double Void = 0.3;           // a side suit it can trump, given two trumps or more

  /// <summary>The seven trumps of <paramref name="trump"/>, strongest first.</summary>
  public static IReadOnlyList<Card> TrumpOrder(Suit trump) =>
  [
    new(Rank.Jack, trump), new(Rank.Jack, Trumps.SameColour(trump)),
    .. new[] { Rank.Ace, Rank.King, Rank.Queen, Rank.Ten, Rank.Nine }.Select(rank => new Card(rank, trump)),
  ];

  /// <summary>The tricks this hand alone should take with <paramref name="trump"/> (its partner's not counted).</summary>
  public static double Tricks(IReadOnlyList<Card> hand, Suit trump)
  {
    var order = TrumpOrder(trump);
    var trumps = hand.Where(c => Trumps.IsTrump(c, trump)).ToList();
    var tricks = trumps.Sum(c => TrumpValue[IndexOf(order, c)]) + LengthBonus * Math.Max(0, trumps.Count - 2);

    foreach (var suit in Enum.GetValues<Suit>().Where(s => s != trump))
    {
      var cards = hand.Where(c => Trumps.EffectiveSuit(c, trump) == suit).ToList();
      var ace = cards.Any(c => c.Rank == Rank.Ace);
      var king = cards.Any(c => c.Rank == Rank.King);
      tricks += (ace ? SideAce : 0)
        + (king && ace ? SideKingWithAce : king && cards.Count >= 2 ? GuardedKing : 0)
        + (cards.Count == 0 && trumps.Count >= 2 ? Void : 0);
    }
    return tricks;
  }

  /// <summary>
  /// The tricks this hand could lose playing alone with <paramref name="trump"/>: missing trumps above its
  /// lowest one (at most one each), every side card but an ace, and one more when the opponents hold more
  /// trumps than it can draw.
  /// </summary>
  public static int Losers(IReadOnlyList<Card> hand, Suit trump) =>
    TrumpLosers(hand, trump) + hand.Count(c => !Trumps.IsTrump(c, trump) && c.Rank != Rank.Ace) + (Undrawable(hand, trump) ? 1 : 0);

  /// <summary>Tricks its trumps could lose to higher trumps it does not hold.</summary>
  public static int TrumpLosers(IReadOnlyList<Card> hand, Suit trump)
  {
    var order = TrumpOrder(trump);
    var held = hand.Where(c => Trumps.IsTrump(c, trump)).Select(c => IndexOf(order, c)).Order().ToList();
    if (held.Count == 0)
      return 0;

    var missingAbove = Enumerable.Range(0, held[^1]).Count(i => !held.Contains(i));
    var outranked = held.Where((position, i) => position > i).Count();
    return Math.Min(missingAbove, outranked);
  }

  /// <summary>The suit this hand is best at, by <paramref name="score"/> (highest wins; ties go to the first suit).</summary>
  public static Suit Best(IReadOnlyList<Card> hand, Func<IReadOnlyList<Card>, Suit, double> score) =>
    Enum.GetValues<Suit>().MaxBy(suit => score(hand, suit));

  private static bool Undrawable(IReadOnlyList<Card> hand, Suit trump)
  {
    var mine = hand.Count(c => Trumps.IsTrump(c, trump));
    return TrumpOrder(trump).Count - mine > mine;
  }

  private static int IndexOf(IReadOnlyList<Card> order, Card card)
  {
    for (var i = 0; i < order.Count; i++)
      if (order[i] == card)
        return i;
    throw new ArgumentException($"{card} is not a trump.", nameof(card));
  }
}
