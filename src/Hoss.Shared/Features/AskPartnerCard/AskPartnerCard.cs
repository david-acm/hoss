using Hoss.Domain;

namespace Hoss.Features.AskPartnerCard;

/// <summary>
/// The lone player answers the exchange in one move: skip, or ask for "your best card" or "your best
/// &lt;suit&gt;" together with the card they get rid of (<paramref name="Discard"/>). The player comes from the
/// route, the request from the body (<see cref="PartnerCardBody"/>).
/// </summary>
public record AskPartnerCard(PlayerId PlayerId, PartnerCardRequest Request, Suit? Suit, Card? Discard);

/// <summary>
/// The HTTP request body: <c>{"request": "BestOf", "suit": "Hearts", "discard": "9D"}</c>,
/// <c>{"request": "BestCard", "discard": "9D"}</c> or <c>{"request": "Skip"}</c>.
/// </summary>
public record PartnerCardBody(PartnerCardRequest Request, Suit? Suit = null, Card? Discard = null);
