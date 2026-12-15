using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Polecat;
using Wolverine.Http;

namespace Hoss.Features.GetGame;

public static class GetGameEndpoint
{
  // Reads the Inline snapshot document: no decider, no replay. ?playerId=N is the viewer: with the seat's token
  // (X-Hoss-Seat) it sees its own cards and a count for every other seat; without it, or with no playerId, it
  // gets the public view with no cards at all (see GameView). Never a 403: the public view is for anyone. In the lobby
  // and once the game is over it also reads tonight's series back along the stored rematch links (RematchChain).
  [WolverineGet("/api/games/{gameId:int}")]
  public static async Task<Results<Ok<GameResponse>, NotFound>> Get(int gameId, int? playerId,
    [FromHeader(Name = SeatToken.Header)] string? seatToken, IQuerySession session, CancellationToken ct)
  {
    var game = await session.LoadAsync<HossGame>(GameId.StreamKeyFor(gameId), ct);
    if (game is null)
      return TypedResults.NotFound();

    var viewer = playerId is { } id && game.Player(new PlayerId(id)) is { } seat && seat.Proves(seatToken) ? seat.Id : (PlayerId?)null;
    var series = RematchChain.Shown(game) ? GameView.SeriesOf(await RematchChain.EarlierAsync(session, game, ct), game) : null;
    return TypedResults.Ok(GameView.For(game, viewer, series));
  }
}
