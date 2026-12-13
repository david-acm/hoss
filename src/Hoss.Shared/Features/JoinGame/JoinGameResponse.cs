using Hoss.Domain;

namespace Hoss.Features.JoinGame;

/// <summary>The seat the caller just took, and the secret that proves it is theirs.</summary>
/// <param name="SeatToken">
/// The seat's secret: send it in the <c>X-Hoss-Seat</c> header with every move of this seat and to see its cards.
/// It is shown only here, once (docs/decisions/0005-seat-tokens.md).
/// </param>
public record JoinGameResponse(int GameId, int PlayerId, Team Team, int Seat, string SeatToken);
