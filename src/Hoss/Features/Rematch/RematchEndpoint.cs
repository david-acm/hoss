using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.Rematch;

public static class RematchEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  // The first press picks a random code (as CreateGame does), starts the new stream and records it on the
  // finished one in the same transaction. Two first presses at once: one wins, the other gets the stream
  // concurrency 409 and nothing of it is kept (the client re-reads the game and follows RematchGameId).
  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/rematch")]
  public static (Results<Ok<RematchResponse>, ProblemHttpResult>, Events, IStartStream?, GameChanged?) Post(
    int gameId,
    int playerId,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game,
    ILogger<Rejection> log)
  {
    var events = RematchDecider.Decide(new Rematch(new PlayerId(playerId), new GameId(Random.Shared.Next(100_000, 1_000_000))), game);
    if (Rejection.From(events, gameId, log) is { } problem)
      return (problem, new Events(), null, null);

    var next = HossGame.Fold(game, events).RematchGameId!.Value;
    if (events.Count == 0)
      return (TypedResults.Ok(new RematchResponse(gameId, next.Value)), new Events(), null, null);

    return (TypedResults.Ok(new RematchResponse(gameId, next.Value)), new Events(events),
      PolecatOps.StartStream<HossGame>(next.StreamKey, [.. RematchDecider.NewGame(game, next)]),
      new GameChanged(gameId));
  }
}
