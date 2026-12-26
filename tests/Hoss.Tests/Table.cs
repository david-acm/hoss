using Hoss.Domain;
using Hoss.Features.PlaceBid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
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

  /// <summary>The time to answer a Hoss with nothing set: 3 seconds.</summary>
  public static HossAnswerTime AnswerTime() => new(new ConfigurationBuilder().Build(), NullLogger<HossAnswerTime>.Instance);

  public static HossGame After(params object[] events) => Given([.. Bidding, .. events]);

  /// <summary>
  /// The bidding of the first hand: <paramref name="winner"/> bids <paramref name="bid"/>, everyone else
  /// passes (Cid, Dee, Ann, Bob order), and the winner names trump next.
  /// </summary>
  public static object[] BiddingWonBy(PlayerId winner, Bid bid) =>
  [
    .. new[] { Cid, Dee, Ann, Bob }.Select(p => Placed(p, p == winner ? bid : Bid.Pass)),
    new V1.BiddingWon(winner, bid),
  ];

  /// <summary>Cid (NS, seat 2) won the bidding at One and names trump.</summary>
  public static object[] SelectingTrump { get; } = [.. Bidding, .. BiddingWonBy(Cid, Bid.One)];

  /// <summary>Cid named Spades: JS (Cid) is the right bar, JC (Ann) the left bar. Cid leads: he won the bid (decision 11).</summary>
  public static object[] PlayingSpades { get; } = [.. SelectingTrump, new V1.TrumpSelected(Cid, Suit.Spades)];

  public static V1.CardPlayed Played(PlayerId player, string card) => new(player, Card.Parse(card));

  /// <summary>
  /// A whole hand of <see cref="FirstHands"/> with Spades trump and Cid leading, trick by trick. NorthSouth
  /// takes tricks 1, 3 and 4 (Cid, Ann, Ann); EastWest takes 2, 5 and 6 (Dee, Bob, Bob).
  /// </summary>
  public static IReadOnlyList<(V1.CardPlayed[] Plays, Seat Winner)> SpadesHand { get; } =
  [
    ([Played(Cid, "JS"), Played(Dee, "QS"), Played(Ann, "9S"), Played(Bob, "10S")], new Seat(2)),
    ([Played(Cid, "KH"), Played(Dee, "AH"), Played(Ann, "JH"), Played(Bob, "QH")], new Seat(3)),
    ([Played(Dee, "AC"), Played(Ann, "KS"), Played(Bob, "QC"), Played(Cid, "9C")], new Seat(0)),
    ([Played(Ann, "JC"), Played(Bob, "AS"), Played(Cid, "KC"), Played(Dee, "QD")], new Seat(0)),
    ([Played(Ann, "KD"), Played(Bob, "AD"), Played(Cid, "JD"), Played(Dee, "10C")], new Seat(1)),
    ([Played(Bob, "10D"), Played(Cid, "9H"), Played(Dee, "10H"), Played(Ann, "9D")], new Seat(1)),
  ];

  /// <summary>The first <paramref name="tricks"/> tricks of <see cref="SpadesHand"/> as events (plays and TrickWon).</summary>
  public static object[] SpadesTricks(int tricks) =>
    [.. SpadesHand.Take(tricks).SelectMany(t => t.Plays.Cast<object>().Append(new V1.TrickWon(t.Winner)))];

  /// <summary>
  /// Ann (NS, seat 0) hosses over two passes, neither Bob nor Dee overcalls, and Ann names
  /// <paramref name="trump"/>: her partner Cid (seat 2) sits out and Ann answers the exchange next.
  /// </summary>
  public static object[] AnnHosses(Suit trump) =>
  [
    .. Bidding, Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Hoss), Placed(Bob, Bid.Pass), Placed(Dee, Bid.Pass),
    new V1.BiddingWon(Ann, Bid.Hoss), new V1.PlayingAlone(Ann, new Seat(2)), new V1.TrumpSelected(Ann, trump),
  ];

  /// <summary>Ann hosses with Spades trump and skips the exchange: Ann leads (decision 11), Cid sits out.</summary>
  public static object[] AnnPlaysAloneSpades { get; } = [.. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.Skip)];

  public static V1.PartnerCardAsked Asked(PlayerId player, PartnerCardRequest request, Suit? suit = null) => new(player, request, suit);

  public static V1.CardDiscarded Discarded(PlayerId player, string card) => new(player, Card.Parse(card));

  public static V1.PartnerCardGiven Gave(PlayerId player, string card) => new(player, Card.Parse(card));
}
