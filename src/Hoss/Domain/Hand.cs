namespace Hoss.Domain;

/// <summary>A bid made this hand, in bidding order.</summary>
public sealed record PlacedBid(PlayerId PlayerId, Seat Seat, Bid Bid);

/// <summary>A completed trick of this hand: who led, the cards in play order and who took it.</summary>
public sealed record TakenTrick(Seat Leader, IReadOnlyList<Play> Plays, Seat Winner);
