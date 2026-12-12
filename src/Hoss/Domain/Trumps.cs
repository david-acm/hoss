namespace Hoss.Domain;

/// <summary>
/// Pure trump/bar ordering. With a trump suit named, the cards rank:
/// right bar (Jack of trump) &gt; left bar (Jack of the same-colour suit, which counts as trump) &gt;
/// the other trumps A, K, Q, 10, 9 &gt; cards of the led suit A..9 &gt; everything else (worthless).
/// Suit questions use the <b>effective</b> suit, so the left bar is a trump and never its printed suit.
/// </summary>
public static class Trumps
{
  /// <summary>The other suit of the same colour: Clubs↔Spades, Diamonds↔Hearts.</summary>
  public static Suit SameColour(Suit suit) => throw new NotImplementedException();

  public static bool IsRightBar(Card card, Suit trump) => throw new NotImplementedException();

  public static bool IsLeftBar(Card card, Suit trump) => throw new NotImplementedException();

  public static bool IsTrump(Card card, Suit trump) => throw new NotImplementedException();

  /// <summary>The suit a card plays as: trump for the left bar, otherwise its printed suit.</summary>
  public static Suit EffectiveSuit(Card card, Suit trump) => throw new NotImplementedException();

  /// <summary>
  /// A comparable strength. With <paramref name="led"/> set, cards that neither follow it nor are trump
  /// score 0 (they cannot win the trick). Without it (sorting a hand), every card ranks by rank.
  /// </summary>
  public static int Strength(Card card, Suit trump, Suit? led = null) => throw new NotImplementedException();

  /// <summary>Orders cards weakest → strongest for the given trump (and optionally the led suit).</summary>
  public static IComparer<Card> Comparer(Suit trump, Suit? led = null) => throw new NotImplementedException();

  /// <summary>
  /// The index (in play order) of the card that wins the trick: the strongest by <see cref="Strength"/>,
  /// with the led suit being the effective suit of the first card.
  /// </summary>
  public static int WinningPlay(IReadOnlyList<Card> trick, Suit trump) => throw new NotImplementedException();

  /// <summary>
  /// The cards a player may play: anything when leading (or when void in the led suit), otherwise only
  /// the cards that follow the led card's effective suit.
  /// </summary>
  public static IReadOnlyList<Card> LegalPlays(IReadOnlyList<Card> hand, Card? led, Suit trump) =>
    throw new NotImplementedException();
}
