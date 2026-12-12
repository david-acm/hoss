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
