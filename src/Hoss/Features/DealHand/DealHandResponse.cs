namespace Hoss.Features.DealHand;

/// <summary>No cards here: each player reads their own hand from GetGame.</summary>
public record DealHandResponse(int GameId, int HandNumber, int Dealer, int CurrentSeat);
