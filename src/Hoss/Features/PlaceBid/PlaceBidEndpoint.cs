using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.PlaceBid;

public static class PlaceBidEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/bids")]
  public static (Results<Ok<PlaceBidResponse>, ProblemHttpResult>, Events, GameChanged?) Post(
    int gameId,
    int playerId,
    BidRequest request,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game)
  {
    var events = PlaceBidDecider.Decide(new PlaceBid(new PlayerId(playerId), request.Bid), game);
    if (Rejection.From(events) is { } problem)
      return (problem, new Events(), null);

    var after = HossGame.Fold(game, events);
    return (TypedResults.Ok(new PlaceBidResponse(
        gameId, playerId, request.Bid, after.Stage, after.CurrentSeat!.Value.Number,
        after.WinningBid?.PlayerId.Value, after.WinningBid?.Bid)),
      new Events(events), new GameChanged(gameId));
  }
}
