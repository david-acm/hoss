using Hoss.Domain;

namespace Hoss.Features.GetGame;

public record GameResponse(int GameId, IReadOnlyList<PlayerView> Players, bool EveryoneReady);

public record PlayerView(int PlayerId, string Name, Team Team, int Seat, bool Ready);
