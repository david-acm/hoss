using Hoss.Domain;

namespace Hoss.Features.PlayCard;

/// <summary>A player plays a card. The player comes from the route, the card from the body (<see cref="CardRequest"/>).</summary>
public record PlayCard(PlayerId PlayerId, Card Card);

/// <summary>The HTTP request body: <c>{"card": "JS"}</c>.</summary>
public record CardRequest(Card Card);
