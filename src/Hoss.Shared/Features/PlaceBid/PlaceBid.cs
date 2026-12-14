using Hoss.Domain;

namespace Hoss.Features.PlaceBid;

/// <summary>A player bids. The player comes from the route, the bid from the body (<see cref="BidRequest"/>).</summary>
public record PlaceBid(PlayerId PlayerId, Bid Bid);

/// <summary>The HTTP request body: <c>{"bid": "Three"}</c> (Pass, One..Six, Hoss, DoubleHoss).</summary>
public record BidRequest(Bid Bid);
