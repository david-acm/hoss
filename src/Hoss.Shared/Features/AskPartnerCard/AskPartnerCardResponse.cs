using Hoss.Domain;

namespace Hoss.Features.AskPartnerCard;

/// <summary>The request, and who moves next: the partner giving a card, or the first leader after a skip.</summary>
public record AskPartnerCardResponse(int GameId, int PlayerId, PartnerCardRequest Request, Suit? Suit, GameStage Stage, int CurrentSeat);
