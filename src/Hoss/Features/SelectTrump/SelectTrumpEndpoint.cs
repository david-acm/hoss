using Hoss.Domain;
using Hoss.Telemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.SelectTrump;

public static class SelectTrumpEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/trump")]
  public static (Results<Ok<SelectTrumpResponse>, ProblemHttpResult>, Events, GameChanged?) Post(
    int gameId,
    int playerId,
    TrumpRequest request,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game,
    TurnMetrics turns,
    ILogger<Rejection> log)
  {
    var events = SelectTrumpDecider.Decide(new SelectTrump(new PlayerId(playerId), request.Suit), game);
    if (Rejection.From(events, gameId, log) is { } problem)
      return (problem, new Events(), null);

    turns.Record(game, events);
    var after = HossGame.Fold(game, events);
    return (TypedResults.Ok(new SelectTrumpResponse(gameId, playerId, after.Trump!.Value, after.Stage, after.CurrentSeat!.Value.Number)),
      new Events(events), new GameChanged(gameId));
  }
}
