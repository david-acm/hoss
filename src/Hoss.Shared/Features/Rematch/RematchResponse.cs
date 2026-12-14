namespace Hoss.Features.Rematch;

/// <param name="RematchGameId">The next game's code: the same for every player who asks.</param>
public record RematchResponse(int GameId, int RematchGameId);
