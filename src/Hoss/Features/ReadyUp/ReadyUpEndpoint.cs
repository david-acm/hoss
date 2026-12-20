using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.ReadyUp;

public static class ReadyUpEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/ready")]
  public static (Results<Ok<ReadyUpResponse>, ProblemHttpResult>, Events, GameChanged?) Post(
    int gameId,
    int playerId,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game,
    ILogger<Rejection> log)
  {
    var events = ReadyUpDecider.Decide(new ReadyUp(new PlayerId(playerId)), game);
    if (Rejection.From(events, gameId, log) is { } problem)
      return (problem, new Events(), null);

    var after = HossGame.Fold(game, events);
    return (TypedResults.Ok(new ReadyUpResponse(gameId, playerId, after.EveryoneReady)), new Events(events),
      new GameChanged(gameId));
  }
}
