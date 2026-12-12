namespace Hoss.Domain;

/// <summary>
/// Which bid values a player may make on their turn (rules 4, 5, 6 and section 5). The PlaceBid decider
/// rejects with <see cref="Reject"/>; the UI offers <see cref="Legal"/> — one rule, two readers.
/// </summary>
public static class BidRules
{
  /// <summary>Why <paramref name="bid"/> can't follow <paramref name="earlier"/>, or null when it may.</summary>
  public static IHossError? Reject(PlayerId player, Bid bid, bool isDealer, IEnumerable<Bid> earlier) =>
    throw new NotImplementedException();

  /// <summary>Every bid the player may make now, lowest first.</summary>
  public static IReadOnlyList<Bid> Legal(bool isDealer, IEnumerable<Bid> earlier) =>
    throw new NotImplementedException();
}
