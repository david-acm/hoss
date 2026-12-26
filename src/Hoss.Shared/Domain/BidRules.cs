namespace Hoss.Domain;

/// <summary>
/// Which bid values a player may make on their turn (section 5, rules 4 and 5). The PlaceBid decider
/// rejects with <see cref="Reject"/>; the UI offers <see cref="Legal"/> — one rule, two readers.
/// Whose turn it is stays with the server (BidOrder): after a Hoss the other three players each get one, so whoever
/// may bid then may answer it with a Double Hoss.
/// </summary>
public static class BidRules
{
  /// <summary>
  /// How long the other three players have to answer a Hoss, from the Hoss itself (rule 5); then whoever has not answered passes. The
  /// table counts it down; the server allows a little more for the network (<c>BotSettings.HossAnswerTime</c>).
  /// </summary>
  public static readonly TimeSpan HossAnswerTime = TimeSpan.FromSeconds(3);

  /// <summary>Why <paramref name="bid"/> can't follow <paramref name="earlier"/>, or null when it may.</summary>
  public static IHossError? Reject(PlayerId player, Bid bid, bool isDealer, IEnumerable<Bid> earlier)
  {
    if (!Enum.IsDefined(bid))
      return new UnknownBid(bid);

    var placed = earlier as IReadOnlyCollection<Bid> ?? [.. earlier];
    if (bid == Bid.DoubleHoss && !placed.Contains(Bid.Hoss))
      return new DoubleHossNotAllowed(player);

    var highest = placed.DefaultIfEmpty(Bid.Pass).Max();
    // Everyone but the caller may answer a Hoss with a Double Hoss: a later one takes it over (rule 5).
    if (bid is not (Bid.Pass or Bid.DoubleHoss) && bid <= highest)
      return new BidTooLow(bid, highest);

    if (bid == Bid.Pass && isDealer && highest == Bid.Pass)
      return new DealerMustBid(player);

    return null;
  }

  /// <summary>Every bid the player may make now, lowest first.</summary>
  public static IReadOnlyList<Bid> Legal(bool isDealer, IEnumerable<Bid> earlier)
  {
    IReadOnlyCollection<Bid> placed = [.. earlier];
    return [.. Enum.GetValues<Bid>().Where(bid => Reject(default, bid, isDealer, placed) is null)];
  }
}
