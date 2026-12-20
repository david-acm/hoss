using Hoss.Domain;

namespace Hoss.Features.DealHand;

/// <summary>The dealer deals the next hand. This is also the HTTP request body.</summary>
public record DealHand(PlayerId PlayerId);
