using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Wolverine.Http;
using Wolverine.Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.ReturnToSeat;

public static class ReturnToSeatEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/return")]
  public static (Results<Ok<ReturnToSeatResponse>, Rejected>, Events, GameChanged?) Post(
    int gameId,
    int playerId,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game) =>
    Move.Answer(game, ReturnToSeatDecider.Decide(new ReturnToSeat(new PlayerId(playerId)), game), (_, events) =>
      new ReturnToSeatResponse(gameId, playerId, events.OfType<V1.PlayerReturned>().Single().Seat.Number));
}
