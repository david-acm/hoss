using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.ReadyUp;

public static class ReadyUpEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/ready")]
  public static (Results<Ok<ReadyUpResponse>, Rejected>, Events, GameChanged?) Post(
    int gameId,
    int playerId,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game) =>
    Move.Answer(game, ReadyUpDecider.Decide(new ReadyUp(new PlayerId(playerId)), game), (after, _) =>
      new ReadyUpResponse(gameId, playerId, after.EveryoneReady));
}
