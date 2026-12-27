using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.AskPartnerCard;

public static class AskPartnerCardEndpoint
{
  /// <summary>The request: who asks at which table comes from the route, the ask and the discard from the body.</summary>
  public record Request([FromRoute] int GameId, [FromRoute] int PlayerId, [FromBody] PartnerCardBody Body)
  {
    public AskPartnerCard Command => new(new PlayerId(PlayerId), Body.Request, Body.Suit, Body.Discard);
  }

  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/partner-card")]
  public static (Results<Ok<AskPartnerCardResponse>, Rejected>, Events, GameChanged?) Post(
    [AsParameters] Request request,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game) =>
    Move.Answer(game, AskPartnerCardDecider.Decide(request.Command, game), (after, _) => Response(request, after));

  private static AskPartnerCardResponse Response(Request request, HossGame after) => new(
    GameId: request.GameId,
    PlayerId: request.PlayerId,
    Request: request.Body.Request,
    Suit: request.Body.Suit,
    Stage: after.Stage,
    CurrentSeat: after.CurrentSeat!.Value.Number);
}
