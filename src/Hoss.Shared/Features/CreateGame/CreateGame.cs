using Hoss.Domain;

namespace Hoss.Features.CreateGame;

/// <summary>Open an empty lobby. The endpoint picks the code; the body is empty.</summary>
public record CreateGame(GameId GameId);
