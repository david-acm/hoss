using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.Discard;

public static class DiscardEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/discard")]
  public static (Results<Ok<DiscardResponse>, ProblemHttpResult>, Events, GameChanged?) Post(
    int gameId,
    int playerId,
    DiscardBody request,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game)
  {
    var events = DiscardDecider.Decide(new Discard(new PlayerId(playerId), request.Card), game);
    if (Rejection.From(events) is { } problem)
      return (problem, new Events(), null);

    var after = HossGame.Fold(game, events);
    return (TypedResults.Ok(new DiscardResponse(gameId, playerId, request.Card, after.Stage, after.CurrentSeat!.Value.Number)),
      new Events(events), new GameChanged(gameId));
  }
}
