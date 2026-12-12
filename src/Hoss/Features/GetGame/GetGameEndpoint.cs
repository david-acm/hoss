using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Polecat;
using Wolverine.Http;

namespace Hoss.Features.GetGame;

public static class GetGameEndpoint
{
  // Reads the Inline snapshot document: no decider, no replay.
  [WolverineGet("/api/games/{gameId:int}")]
  public static async Task<Results<Ok<GameResponse>, NotFound>> Get(int gameId, IQuerySession session, CancellationToken ct)
  {
    var game = await session.LoadAsync<HossGame>(GameId.StreamKeyFor(gameId), ct);
    return game is null ? TypedResults.NotFound() : TypedResults.Ok(ToResponse(game));
  }

  public static GameResponse ToResponse(HossGame game) => new(
    game.GameId.Value,
    [.. game.Players.Select(p => new PlayerView(p.Id.Value, p.Name, p.Team, p.Seat.Number, p.Ready))],
    game.EveryoneReady)
  {
    Stage = game.Stage,
    HandNumber = game.HandNumber,
    Dealer = game.Dealer?.Number,
    CurrentSeat = game.CurrentSeat?.Number,
    Hands = [.. game.Hands.Select(h => new HandView(game.PlayerAt(h.Seat).Id.Value, h.Seat.Number, h.Cards))],
    Bids = [.. game.Bids.Select(ToView)],
    WinningBid = game.WinningBid is { } won ? ToView(won) : null,
    Scores = new ScoresView(game.Scores.NorthSouth, game.Scores.EastWest),
  };

  private static BidView ToView(PlacedBid bid) => new(bid.PlayerId.Value, bid.Seat.Number, bid.Bid);
}
