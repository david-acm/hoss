using Hoss.Domain;

namespace Hoss.Features.ReadyUp;

/// <summary>A seated player says they are ready. The player comes from the route; there is no body.</summary>
public record ReadyUp(PlayerId PlayerId);
