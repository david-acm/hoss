namespace Hoss.Domain;

/// <summary>A bid made this hand, in bidding order.</summary>
public sealed record PlacedBid(PlayerId PlayerId, Seat Seat, Bid Bid);
