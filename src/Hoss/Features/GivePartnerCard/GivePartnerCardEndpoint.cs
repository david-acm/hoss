using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.GivePartnerCard;

public static class GivePartnerCardEndpoint
{
  /// <summary>The request: who gives at which table comes from the route, the card from the body.</summary>
  public record Request([FromRoute] int GameId, [FromRoute] int PlayerId, [FromBody] GiveCardBody Body)
  {
    public GivePartnerCard Command => new(new PlayerId(PlayerId), Body.Card);
  }

  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/given-card")]
  public static (Results<Ok<GivePartnerCardResponse>, Rejected>, Events, GameChanged?) Post(
    [AsParameters] Request request,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game) =>
    Move.Answer(game, GivePartnerCardDecider.Decide(request.Command, game), (after, _) =>
      new GivePartnerCardResponse(request.GameId, request.PlayerId, request.Body.Card, after.Stage, after.CurrentSeat!.Value.Number));
}
