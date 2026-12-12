using Hoss.Domain;

namespace Hoss.Features.GetGame;

/// <summary>
/// One viewer's view of the game: <see cref="Hand"/> holds the viewer's own cards and nothing else; every
/// seat shows only how many cards it holds. Without a viewer the hand is empty.
/// </summary>
public record GameResponse(int GameId, IReadOnlyList<PlayerView> Players, bool EveryoneReady, IReadOnlyList<Card> Hand);

public record PlayerView(int PlayerId, string Name, Team Team, int Seat, bool Ready, int Cards);
