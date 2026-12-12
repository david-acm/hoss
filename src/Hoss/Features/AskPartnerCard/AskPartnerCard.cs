using Hoss.Domain;

namespace Hoss.Features.AskPartnerCard;

/// <summary>
/// The lone player answers the exchange: skip, "your best card" or "your best &lt;suit&gt;". The player comes
/// from the route, the request from the body (<see cref="PartnerCardBody"/>).
/// </summary>
public record AskPartnerCard(PlayerId PlayerId, PartnerCardRequest Request, Suit? Suit);

/// <summary>The HTTP request body: <c>{"request": "BestOf", "suit": "Hearts"}</c>, <c>{"request": "BestCard"}</c> or <c>{"request": "Skip"}</c>.</summary>
public record PartnerCardBody(PartnerCardRequest Request, Suit? Suit = null);
