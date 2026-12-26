using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;

namespace Hoss.Features;

/// <summary>
/// Wolverine middleware on every seat move (<c>/players/{playerId}/...</c>): the caller must send the seat's token
/// in the <see cref="SeatToken.Header"/> header, or gets a 403 and nothing runs (docs/decisions/0005-seat-tokens.md).
/// It runs after <c>[WriteAggregate]</c> loaded the game, so it checks against the stream's own seats. A player who
/// is not seated passes through to the decider's 400 (<see cref="PlayerNotInGame"/>), and a game that does not exist
/// (a null game: the guard runs before the 404 check) to the 404: there is no seat to protect.
/// A move that takes a body has it read first, so one that can't be read is a 400 whoever sends it: it says nothing
/// about the seat, and nothing runs then either.
/// </summary>
public static class SeatGuard
{
  public const string Title = ProblemTitles.SeatTokenRequired;

  /// <summary>The chains it guards: every route with a <c>{playerId}</c> segment.</summary>
  public static bool Guards(HttpChain chain) =>
    chain.RoutePattern?.Parameters.Any(p => p.Name == "playerId") == true;

  public static ProblemDetails Before(int playerId, HossGame? game, [FromHeader(Name = SeatToken.Header)] string? seatToken) =>
    Check(game, new PlayerId(playerId), seatToken);

  /// <summary>The same check, for a move that names its seat in the body (DealHand).</summary>
  public static ProblemDetails Check(HossGame? game, PlayerId playerId, string? seatToken) =>
    game?.Player(playerId) is not { } seat || seat.Proves(seatToken)
      ? WolverineContinue.NoProblems
      : new ProblemDetails
      {
        Status = StatusCodes.Status403Forbidden,
        Title = Title,
        Detail = $"Player {playerId.Value} plays from the browser that took the seat: send its token in the {SeatToken.Header} header.",
      };
}
