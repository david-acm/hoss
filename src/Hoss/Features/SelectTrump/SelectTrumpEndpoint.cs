using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.SelectTrump;

public static class SelectTrumpEndpoint
{
  /// <summary>The request: who names trump at which table comes from the route, the suit from the body.</summary>
  public record Request([FromRoute] int GameId, [FromRoute] int PlayerId, [FromBody] TrumpRequest Body)
  {
    public SelectTrump Command => new(new PlayerId(PlayerId), Body.Suit);
  }

  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/trump")]
  public static (Results<Ok<SelectTrumpResponse>, Rejected>, Events, GameChanged?) Post(
    [AsParameters] Request request,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game) =>
    Move.Answer(game, SelectTrumpDecider.Decide(request.Command, game), (after, _) =>
      new SelectTrumpResponse(request.GameId, request.PlayerId, after.Trump!.Value, after.Stage, after.CurrentSeat!.Value.Number));
}
