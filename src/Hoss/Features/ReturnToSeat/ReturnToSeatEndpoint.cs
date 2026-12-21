using Hoss.Domain;
using Hoss.Telemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Wolverine.Http;
using Wolverine.Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.ReturnToSeat;

public static class ReturnToSeatEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/return")]
  public static (Results<Ok<ReturnToSeatResponse>, ProblemHttpResult>, Events, GameChanged?) Post(
    int gameId,
    int playerId,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game,
    TurnMetrics turns,
    ILogger<Rejection> log)
  {
    var events = ReturnToSeatDecider.Decide(new ReturnToSeat(new PlayerId(playerId)), game);
    if (Rejection.From(events, gameId, log) is { } problem)
      return (problem, new Events(), null);

    turns.Record(game, events);
    var back = events.OfType<V1.PlayerReturned>().Single();
    return (TypedResults.Ok(new ReturnToSeatResponse(gameId, playerId, back.Seat.Number)), new Events(events), new GameChanged(gameId));
  }
}
