namespace Hoss.Domain;

/// <summary>
/// Who may bid now (section 5). Bids go once round the table from left of the dealer. A Hoss stops that round: from then on
/// the other three players, the caller's partner included, are asked at the same time, each to answer once, whether or not
/// they have already bid (decision 5). The bidding ends when all have answered, and the last Double Hoss gets it. The one place that says so:
/// <see cref="HossGame.ToMove"/> reads it, and the PlaceBid decider ends the bidding when nobody is left to ask.
/// </summary>
public static class BidOrder
{
  /// <summary>
  /// The seats asked to bid after <paramref name="bids"/> (this hand's, in the order they were made): one as the bids go
  /// round, after a Hoss each other player still to answer (clockwise from the caller), none when bidding is over.
  /// </summary>
  public static IReadOnlyList<Seat> Asked(Seat dealer, IReadOnlyList<PlacedBid> bids)
  {
    if (bids.Count == 0)
      return [dealer.Next()];

    if (bids.FirstOrDefault(b => b.Bid == Bid.Hoss) is { } hoss)
    {
      var answered = bids.SkipWhile(b => b != hoss).Skip(1).Select(b => b.Seat).ToHashSet();
      Seat[] others = [hoss.Seat.Next(), hoss.Seat.Next().Next(), hoss.Seat.Next().Next().Next()];
      return [.. others.Where(seat => !answered.Contains(seat))];
    }

    var last = bids[^1].Seat;
    return last == dealer ? [] : [last.Next()];
  }

  /// <summary>
  /// The bid that wins once bidding is over: the highest, and of several Double Hosses the last one. Any other bid is strictly
  /// higher than those before it, and the stuck dealer guarantees it is not a Pass.
  /// </summary>
  public static PlacedBid Winner(IReadOnlyList<PlacedBid> bids) => bids.Last(b => b.Bid == bids.Max(other => other.Bid));
}
