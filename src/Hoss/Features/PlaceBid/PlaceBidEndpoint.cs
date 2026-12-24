using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.PlaceBid;

public static class PlaceBidEndpoint
{
  /// <summary>The request: who bids at which table comes from the route, the bid from the body.</summary>
  public record Request([FromRoute] int GameId, [FromRoute] int PlayerId, [FromBody] BidRequest Body)
  {
    public PlaceBid Command => new(new PlayerId(PlayerId), Body.Bid);
  }

  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/bids")]
  public static (Results<Ok<PlaceBidResponse>, Rejected>, Events, GameChanged?) Post(
    [AsParameters] Request request,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game) =>
    Move.Answer(game, PlaceBidDecider.Decide(request.Command, game), (after, _) =>
      new PlaceBidResponse(
        request.GameId, request.PlayerId, request.Body.Bid, after.Stage, after.CurrentSeat!.Value.Number,
        after.WinningBid?.PlayerId.Value, after.WinningBid?.Bid));
}
