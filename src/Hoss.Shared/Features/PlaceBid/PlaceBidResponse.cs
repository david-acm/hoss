using Hoss.Domain;

namespace Hoss.Features.PlaceBid;

/// <summary>The bid, and where bidding stands after it (the winner once all four have bid).</summary>
public record PlaceBidResponse(int GameId, int PlayerId, Bid Bid, GameStage Stage, int CurrentSeat, int? WinnerPlayerId, Bid? WinningBid);
