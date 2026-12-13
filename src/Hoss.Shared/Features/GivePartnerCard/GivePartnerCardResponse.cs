using Hoss.Domain;

namespace Hoss.Features.GivePartnerCard;

/// <summary>The card given, and who leads the first trick.</summary>
public record GivePartnerCardResponse(int GameId, int PlayerId, Card Card, GameStage Stage, int CurrentSeat);
