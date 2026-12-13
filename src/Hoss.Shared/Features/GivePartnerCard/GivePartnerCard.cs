using Hoss.Domain;

namespace Hoss.Features.GivePartnerCard;

/// <summary>The partner who sits out gives the lone player a card. The player comes from the route, the card from the body (<see cref="GiveCardBody"/>).</summary>
public record GivePartnerCard(PlayerId PlayerId, Card Card);

/// <summary>The HTTP request body: <c>{"card": "KH"}</c>.</summary>
public record GiveCardBody(Card Card);
