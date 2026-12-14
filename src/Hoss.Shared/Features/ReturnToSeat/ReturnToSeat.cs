using Hoss.Domain;

namespace Hoss.Features.ReturnToSeat;

/// <summary>A player who left comes back to their seat. The player comes from the route; there is no body.</summary>
public record ReturnToSeat(PlayerId PlayerId);
