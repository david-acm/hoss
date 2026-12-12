namespace Hoss.Domain;

/// <summary>The cards one seat holds.</summary>
public sealed record SeatHand(Seat Seat, IReadOnlyList<Card> Cards);

/// <summary>A bid made this hand, in bidding order.</summary>
public sealed record PlacedBid(PlayerId PlayerId, Seat Seat, Bid Bid);
