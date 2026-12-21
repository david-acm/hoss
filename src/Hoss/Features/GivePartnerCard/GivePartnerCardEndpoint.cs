using Hoss.Domain;
using Hoss.Telemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.GivePartnerCard;

public static class GivePartnerCardEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/given-card")]
  public static (Results<Ok<GivePartnerCardResponse>, ProblemHttpResult>, Events, GameChanged?) Post(
    int gameId,
    int playerId,
    GiveCardBody request,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game,
    TurnMetrics turns,
    ILogger<Rejection> log)
  {
    var events = GivePartnerCardDecider.Decide(new GivePartnerCard(new PlayerId(playerId), request.Card), game);
    if (Rejection.From(events, gameId, log) is { } problem)
      return (problem, new Events(), null);

    turns.Record(game, events);
    var after = HossGame.Fold(game, events);
    return (TypedResults.Ok(new GivePartnerCardResponse(gameId, playerId, request.Card, after.Stage, after.CurrentSeat!.Value.Number)),
      new Events(events), new GameChanged(gameId));
  }
}
