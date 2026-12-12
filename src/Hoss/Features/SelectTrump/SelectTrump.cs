using Hoss.Domain;

namespace Hoss.Features.SelectTrump;

/// <summary>The bid winner names trump. The player comes from the route, the suit from the body (<see cref="TrumpRequest"/>).</summary>
public record SelectTrump(PlayerId PlayerId, Suit Trump);

/// <summary>The HTTP request body: <c>{"suit": "Hearts"}</c>.</summary>
public record TrumpRequest(Suit Suit);
