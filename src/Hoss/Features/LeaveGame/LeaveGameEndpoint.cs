using Hoss.Domain;
using Hoss.Telemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Wolverine.Http;
using Wolverine.Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.LeaveGame;

public static class LeaveGameEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/leave")]
  public static (Results<Ok<LeaveGameResponse>, ProblemHttpResult>, Events, GameChanged?) Post(
    int gameId,
    int playerId,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game,
    TurnMetrics turns,
    ILogger<Rejection> log)
  {
    var events = LeaveGameDecider.Decide(new LeaveGame(new PlayerId(playerId)), game);
    if (Rejection.From(events, gameId, log) is { } problem)
      return (problem, new Events(), null);

    turns.Record(game, events);
    var left = events.OfType<V1.PlayerLeft>().Single();
    return (TypedResults.Ok(new LeaveGameResponse(gameId, playerId, left.Seat.Number)), new Events(events), new GameChanged(gameId));
  }
}
