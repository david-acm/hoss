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
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game,
    HossAnswerTime answerTime) =>
    Move.Answer(game, PlaceBidDecider.Decide(request.Command, game, answerTime.Seconds), (after, _) => Response(request, after));

  private static PlaceBidResponse Response(Request request, HossGame after) => new(
    GameId: request.GameId,
    PlayerId: request.PlayerId,
    Bid: request.Body.Bid,
    Stage: after.Stage,
    CurrentSeat: after.CurrentSeat!.Value.Number,
    WinnerPlayerId: after.WinningBid?.PlayerId.Value,
    WinningBid: after.WinningBid?.Bid);
}
