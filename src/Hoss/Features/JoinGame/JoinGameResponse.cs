using Hoss.Domain;

namespace Hoss.Features.JoinGame;

public record JoinGameResponse(int GameId, int PlayerId, Team Team, int Seat, string SeatToken);
