namespace Hoss.Domain;

/// <summary>
/// Pure trump/bar ordering. With a trump suit named, the cards rank:
/// right bar (Jack of trump) &gt; left bar (Jack of the same-colour suit, which counts as trump) &gt;
/// the other trumps A, K, Q, 10, 9 &gt; cards of the led suit A..9 &gt; everything else (worthless).
/// Suit questions use the <b>effective</b> suit, so the left bar is a trump and never its printed suit.
/// </summary>
public static class Trumps
{
  private const int RightBar = 30;
  private const int LeftBar = 20;
  private const int TrumpBase = 10;   // + rank: 10..15
  private const int FollowBase = 1;   // + rank: 1..6; 0 = cannot win

  /// <summary>The other suit of the same colour: Clubs↔Spades, Diamonds↔Hearts.</summary>
  public static Suit SameColour(Suit suit) => suit switch
  {
    Suit.Clubs => Suit.Spades,
    Suit.Spades => Suit.Clubs,
    Suit.Diamonds => Suit.Hearts,
    Suit.Hearts => Suit.Diamonds,
    _ => throw new ArgumentOutOfRangeException(nameof(suit), suit, null),
  };

  public static bool IsRightBar(Card card, Suit trump) => card.Rank == Rank.Jack && card.Suit == trump;

  public static bool IsLeftBar(Card card, Suit trump) => card.Rank == Rank.Jack && card.Suit == SameColour(trump);

  public static bool IsTrump(Card card, Suit trump) => card.Suit == trump || IsLeftBar(card, trump);

  /// <summary>The suit a card plays as: trump for the left bar, otherwise its printed suit.</summary>
  public static Suit EffectiveSuit(Card card, Suit trump) => IsLeftBar(card, trump) ? trump : card.Suit;

  /// <summary>
  /// A comparable strength. With <paramref name="led"/> set, cards that neither follow it nor are trump
  /// score 0 (they cannot win the trick). Without it (sorting a hand), every card ranks by rank.
  /// </summary>
  public static int Strength(Card card, Suit trump, Suit? led = null) => card switch
  {
    _ when IsRightBar(card, trump) => RightBar,
    _ when IsLeftBar(card, trump) => LeftBar,
    _ when card.Suit == trump => TrumpBase + (int)card.Rank,
    _ when led is null || card.Suit == led => FollowBase + (int)card.Rank,
    _ => 0,
  };

  /// <summary>Orders cards weakest → strongest for the given trump (and optionally the led suit).</summary>
  public static IComparer<Card> Comparer(Suit trump, Suit? led = null) =>
    Comparer<Card>.Create((x, y) => Strength(x, trump, led).CompareTo(Strength(y, trump, led)));

  /// <summary>
  /// The index (in play order) of the card that wins the trick: the strongest by <see cref="Strength"/>,
  /// with the led suit being the effective suit of the first card.
  /// </summary>
  public static int WinningPlay(IReadOnlyList<Card> trick, Suit trump)
  {
    ArgumentOutOfRangeException.ThrowIfZero(trick.Count);
    var led = EffectiveSuit(trick[0], trump);

    var winner = 0;
    for (var i = 1; i < trick.Count; i++)
      if (Strength(trick[i], trump, led) > Strength(trick[winner], trump, led))
        winner = i;
    return winner;
  }

  /// <summary>
  /// The cards a player may play: anything when leading (or when void in the led suit), otherwise only
  /// the cards that follow the led card's effective suit.
  /// </summary>
  public static IReadOnlyList<Card> LegalPlays(IReadOnlyList<Card> hand, Card? led, Suit trump)
  {
    if (led is null)
      return hand;

    var ledSuit = EffectiveSuit(led, trump);
    var following = hand.Where(c => EffectiveSuit(c, trump) == ledSuit).ToList();
    return following.Count > 0 ? following : hand;
  }
}
