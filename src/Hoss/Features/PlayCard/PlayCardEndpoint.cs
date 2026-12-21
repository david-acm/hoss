using Hoss.Domain;
using Hoss.Telemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Wolverine.Http;
using Wolverine.Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.PlayCard;

public static class PlayCardEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/cards")]
  public static (Results<Ok<PlayCardResponse>, ProblemHttpResult>, Events, GameChanged?) Post(
    int gameId,
    int playerId,
    CardRequest request,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game,
    TurnMetrics turns,
    ILogger<Rejection> log)
  {
    var events = PlayCardDecider.Decide(new PlayCard(new PlayerId(playerId), request.Card), game);
    if (Rejection.From(events, gameId, log) is { } problem)
      return (problem, new Events(), null);

    turns.Record(game, events);
    var after = HossGame.Fold(game, events);
    return (TypedResults.Ok(new PlayCardResponse(
        gameId, playerId, request.Card, after.Stage, after.CurrentSeat?.Number,
        events.OfType<V1.TrickWon>().SingleOrDefault()?.Seat.Number,
        events.OfType<V1.HandScored>().SingleOrDefault()?.Points,
        after.Scores.NorthSouth, after.Scores.EastWest, after.Winner)),
      new Events(events), new GameChanged(gameId));
  }
}
