using Hoss.Domain;

namespace Hoss.Features.SelectTrump;

/// <summary>The trump, and who leads the first trick.</summary>
public record SelectTrumpResponse(int GameId, int PlayerId, Suit Trump, GameStage Stage, int CurrentSeat);
