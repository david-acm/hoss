using Hoss.Domain;

namespace Hoss.Features.Discard;

/// <summary>The lone player discards a card after receiving the partner's. The player comes from the route, the card from the body (<see cref="DiscardBody"/>).</summary>
public record Discard(PlayerId PlayerId, Card Card);

/// <summary>The HTTP request body: <c>{"card": "9D"}</c>.</summary>
public record DiscardBody(Card Card);
