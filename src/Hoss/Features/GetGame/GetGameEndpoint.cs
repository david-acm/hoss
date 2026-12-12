using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Polecat;
using Wolverine.Http;

namespace Hoss.Features.GetGame;

public static class GetGameEndpoint
{
  // Reads the Inline snapshot document: no decider, no replay. ?playerId=N is the viewer: it sees its own
  // cards and a count for every other seat; without it no cards are shown at all (see GameView).
  [WolverineGet("/api/games/{gameId:int}")]
  public static async Task<Results<Ok<GameResponse>, NotFound>> Get(int gameId, int? playerId, IQuerySession session, CancellationToken ct)
  {
    var game = await session.LoadAsync<HossGame>(GameId.StreamKeyFor(gameId), ct);
    return game is null
      ? TypedResults.NotFound()
      : TypedResults.Ok(GameView.For(game, playerId is { } id ? new PlayerId(id) : null));
  }
}
