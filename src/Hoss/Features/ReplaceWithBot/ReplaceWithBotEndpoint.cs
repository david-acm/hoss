using Hoss.Domain;
using Hoss.Telemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Wolverine.Http;
using Wolverine.Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.ReplaceWithBot;

public static class ReplaceWithBotEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/replace-with-bot")]
  public static (Results<Ok<ReplaceWithBotResponse>, ProblemHttpResult>, Events, GameChanged?) Post(
    int gameId,
    int playerId,
    ReplaceWithBotRequest request,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game,
    TurnMetrics turns,
    ILogger<Rejection> log)
  {
    var events = ReplaceWithBotDecider.Decide(new ReplaceWithBot(new PlayerId(playerId), request.Seat, request.Level), game);
    if (Rejection.From(events, gameId, log) is { } problem)
      return (problem, new Events(), null);

    turns.Record(game, events);
    var took = events.OfType<V1.BotTookSeat>().Single();
    return (TypedResults.Ok(new ReplaceWithBotResponse(gameId, took.Seat.Number, took.Name, took.Level)), new Events(events),
      new GameChanged(gameId));
  }
}
