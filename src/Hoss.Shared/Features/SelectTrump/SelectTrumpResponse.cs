using Hoss.Domain;

namespace Hoss.Features.SelectTrump;

/// <summary>The trump, and who moves next: the first leader, or the lone player who answers the exchange.</summary>
public record SelectTrumpResponse(int GameId, int PlayerId, Suit Trump, GameStage Stage, int CurrentSeat);
