namespace Hoss.Domain;

/// <summary>
/// Whose turn it is to bid (section 5). Bids go once round the table from left of the dealer. A Hoss stops that round:
/// from then on only the caller's two opponents are asked, clockwise from the caller, each once, whether or not they have
/// already bid (decision 5). A Double Hoss ends the bidding. The one place that says so: <see cref="HossGame"/> moves the
/// turn by it, and the PlaceBid decider ends the bidding when nobody is left to ask.
/// </summary>
public static class BidOrder
{
  /// <summary>The seat to bid after <paramref name="bids"/> (this hand's, in bidding order), or null when bidding is over.</summary>
  public static Seat? Next(Seat dealer, IReadOnlyList<PlacedBid> bids)
  {
    if (bids.Count == 0)
      return dealer.Next();

    if (bids.Any(b => b.Bid == Bid.DoubleHoss))
      return null;

    if (bids.FirstOrDefault(b => b.Bid == Bid.Hoss) is { } hoss)
    {
      // Seats alternate teams, so the opponents sit either side of the caller. Read from the answers given, not from the
      // last seat: a hand stored before December 25, 2026 may have asked the dealer first.
      var answered = bids.SkipWhile(b => b != hoss).Skip(1).Select(b => b.Seat).ToHashSet();
      Seat[] opponents = [hoss.Seat.Next(), hoss.Seat.Next().Next().Next()];
      return opponents.Where(seat => !answered.Contains(seat)).Cast<Seat?>().FirstOrDefault();
    }

    var last = bids[^1].Seat;
    return last == dealer ? null : last.Next();
  }
}
