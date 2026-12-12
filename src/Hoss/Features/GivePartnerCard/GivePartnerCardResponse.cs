using Hoss.Domain;

namespace Hoss.Features.GivePartnerCard;

/// <summary>The card given, and the lone player who discards next.</summary>
public record GivePartnerCardResponse(int GameId, int PlayerId, Card Card, GameStage Stage, int CurrentSeat);
