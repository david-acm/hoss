using Hoss.Domain;

namespace Hoss.Features.Discard;

/// <summary>The card discarded, and who leads the first trick.</summary>
public record DiscardResponse(int GameId, int PlayerId, Card Card, GameStage Stage, int CurrentSeat);
