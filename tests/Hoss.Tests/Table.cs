using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests;

/// <summary>
/// Test builders past the lobby. The table is <see cref="Lobby.FullTable"/>: Ann (NS, seat 0, id 1),
/// Bob (EW, seat 1, id 2), Cid (NS, seat 2, id 3), Dee (EW, seat 3, id 4). Bob deals the first hand,
/// so the bidding order is Cid, Dee, Ann, Bob.
/// </summary>
public static class Table
{
  public static readonly PlayerId Ann = new(1);
  public static readonly PlayerId Bob = new(2);
  public static readonly PlayerId Cid = new(3);
  public static readonly PlayerId Dee = new(4);

  /// <summary>Four seated and ready: waiting for Bob (seat 1) to deal.</summary>
  public static object[] ReadyToDeal { get; } = [.. FullTable, Ready(1), Ready(2), Ready(3), Ready(4)];

  public static IReadOnlyList<Card> Cards(string cards) => [.. cards.Split(' ').Select(Card.Parse)];

  /// <summary>
  /// <see cref="Deck.All"/> dealt one at a time from seat 2 (left of the dealer, seat 1): the hands
  /// <see cref="DealHand"/> produces from the unshuffled deck.
  /// </summary>
  public static IReadOnlyDictionary<Seat, IReadOnlyList<Card>> FirstHands { get; } = new Dictionary<Seat, IReadOnlyList<Card>>
  {
    [new Seat(0)] = Cards("JC 9D KD JH 9S KS"),
    [new Seat(1)] = Cards("QC 10D AD QH 10S AS"),
    [new Seat(2)] = Cards("9C KC JD 9H KH JS"),
    [new Seat(3)] = Cards("10C AC QD 10H AH QS"),
  };

  public static V1.HandDealt Dealt { get; } = new(1, new Seat(1), FirstHands);

  /// <summary>The first hand is dealt; Cid (seat 2) bids first.</summary>
  public static object[] Bidding { get; } = [.. ReadyToDeal, Dealt];

  public static V1.BidPlaced Placed(PlayerId player, Bid bid) => new(player, bid);

  public static HossGame After(params object[] events) => Given([.. Bidding, .. events]);
}
