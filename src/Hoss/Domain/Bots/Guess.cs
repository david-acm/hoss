namespace Hoss.Domain.Bots;

/// <summary>
/// One guess at where the cards a seat cannot see lie, consistent with what it knows: how many cards each seat holds and
/// the suits a seat has shown it is out of (it did not follow them). Cards nobody plays with (a lone player's discard, the
/// hand of the partner who sits out) may be left over.
/// </summary>
internal static class Guess
{
  private const int Attempts = 20;

  /// <summary>Adds a random guess of <paramref name="unseen"/> to <paramref name="hands"/>, respecting the voids if it can.</summary>
  /// <param name="hands">Each seat's known cards (the guessing seat's own hand); the guessed cards are added.</param>
  /// <param name="unseen">The cards to place.</param>
  /// <param name="need">How many cards to add to each seat.</param>
  /// <param name="voids">Per seat, a bit per effective suit it holds none of.</param>
  public static void Deal(int[] hands, int unseen, ReadOnlySpan<int> need, ReadOnlySpan<int> voids, TrumpTable table, Random rng)
  {
    var cards = CardBits.Indices(unseen).ToArray();
    var spare = cards.Length;
    foreach (var n in need)
      spare -= n;

    var known = (int[])hands.Clone();
    for (var attempt = 0; attempt < Attempts; attempt++)
    {
      known.CopyTo(hands, 0);
      if (TryDeal(hands, cards, need, attempt < Attempts - 1 ? voids : new int[Seat.Count], spare, table, rng))
        return;
    }
    throw new InvalidOperationException("No deal fits the card counts.");
  }

  /// <summary>A random guess before any card is played: no seat has shown a void yet, so no trump matters.</summary>
  public static void Deal(int[] hands, int unseen, ReadOnlySpan<int> need, Random rng) =>
    Deal(hands, unseen, need, new int[Seat.Count], TrumpTable.For(Suit.Spades), rng);

  private static bool TryDeal(int[] hands, int[] cards, ReadOnlySpan<int> need, ReadOnlySpan<int> voids, int spare, TrumpTable table, Random rng)
  {
    rng.Shuffle(cards);
    Span<int> left = stackalloc int[Seat.Count];
    need.CopyTo(left);
    foreach (var card in cards)
    {
      var suitBit = 1 << table.EffectiveSuit[card];
      var room = spare;
      for (var s = 0; s < Seat.Count; s++)
        if ((voids[s] & suitBit) == 0)
          room += left[s];
      if (room == 0)
        return false;

      var pick = rng.Next(room);
      var placed = false;
      for (var s = 0; s < Seat.Count && !placed; s++)
      {
        if ((voids[s] & suitBit) != 0)
          continue;
        if (pick < left[s])
        {
          hands[s] |= 1 << card;
          left[s]--;
          placed = true;
        }
        else
          pick -= left[s];
      }
      if (!placed)
        spare--;
    }
    return true;
  }
}
