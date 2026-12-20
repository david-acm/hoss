using System.Text.Json.Serialization;

namespace Hoss.Domain;

/// <summary>A bid made this hand, in bidding order.</summary>
public sealed record PlacedBid(PlayerId PlayerId, Seat Seat, Bid Bid);

/// <summary>A completed trick of this hand: who led, the cards in play order and who took it.</summary>
public sealed record TakenTrick(Seat Leader, IReadOnlyList<Play> Plays, Seat Winner);

/// <summary>
/// How a finished hand went, kept on the table until the next deal so the players can see the summary:
/// the winning bid, trump, who went alone, the bidding team's points and the tricks each team took.
/// </summary>
public sealed record HandResult(
  int HandNumber, PlacedBid WinningBid, Suit Trump, Seat? LoneSeat, int Points, int NorthSouthTricks, int EastWestTricks)
{
  [JsonIgnore]
  public Team BiddingTeam => WinningBid.Seat.Team;
}

/// <summary>
/// One line of the game's hand-by-hand history, recorded when a hand is scored: who dealt, the winning bid
/// (its bidder's seat, and so their team), the tricks the bidders took, each team's points from the hand
/// and the game totals after it. Nothing in it is hidden from anyone.
/// </summary>
public sealed record ScoredHand(
  int HandNumber, Seat Dealer, PlacedBid WinningBid, int BidderTricks, int NorthSouthPoints, int EastWestPoints, GameScore Totals)
{
  [JsonIgnore]
  public Team BiddingTeam => WinningBid.Seat.Team;
}

/// <summary>
/// A scored hand's cards as they were dealt (before any Hoss swap), and the swap itself: kept from the hand's scoring
/// until the next deal so the players can look back at it (SEE THE HANDS). Only a scored hand is ever kept here; the
/// hand in play is not. The lone player's discard is not part of it: it is never kept or shown (rules: the exchange).
/// </summary>
public sealed record DealtHand(int HandNumber, Seat Dealer, IReadOnlyDictionary<Seat, IReadOnlyList<Card>> Hands)
{
  /// <summary>The seat that went alone (Hoss or Double Hoss), or null.</summary>
  public Seat? LoneSeat { get; init; }

  /// <summary>The lone player's partner, who sat out, or null.</summary>
  public Seat? SittingOut { get; init; }

  /// <summary>What the lone player asked their partner for (a skip included), or null without a lone player.</summary>
  public PartnerAsk? Ask { get; init; }

  /// <summary>The card the partner gave, or null (a skip, or no lone player).</summary>
  public Card? Given { get; init; }
}
