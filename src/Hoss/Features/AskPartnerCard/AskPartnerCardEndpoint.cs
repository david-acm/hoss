using Hoss.Domain;
using Hoss.Telemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.AskPartnerCard;

public static class AskPartnerCardEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/partner-card")]
  public static (Results<Ok<AskPartnerCardResponse>, ProblemHttpResult>, Events, GameChanged?) Post(
    int gameId,
    int playerId,
    PartnerCardBody request,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game,
    TurnMetrics turns,
    ILogger<Rejection> log)
  {
    var events = AskPartnerCardDecider.Decide(new AskPartnerCard(new PlayerId(playerId), request.Request, request.Suit, request.Discard), game);
    if (Rejection.From(events, gameId, log) is { } problem)
      return (problem, new Events(), null);

    turns.Record(game, events);
    var after = HossGame.Fold(game, events);
    return (TypedResults.Ok(new AskPartnerCardResponse(gameId, playerId, request.Request, request.Suit, after.Stage, after.CurrentSeat!.Value.Number)),
      new Events(events), new GameChanged(gameId));
  }
}
