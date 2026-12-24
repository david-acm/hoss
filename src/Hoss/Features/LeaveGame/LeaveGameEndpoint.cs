using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Wolverine.Http;
using Wolverine.Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.LeaveGame;

public static class LeaveGameEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/leave")]
  public static (Results<Ok<LeaveGameResponse>, Rejected>, Events, GameChanged?) Post(
    int gameId,
    int playerId,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game) =>
    Move.Answer(game, LeaveGameDecider.Decide(new LeaveGame(new PlayerId(playerId)), game), (_, events) =>
      new LeaveGameResponse(gameId, playerId, events.OfType<V1.PlayerLeft>().Single().Seat.Number));
}
