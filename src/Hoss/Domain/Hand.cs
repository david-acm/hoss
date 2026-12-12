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
