using Hoss.Domain;
using Hoss.Tables;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.CreateGame;

public static class CreateGameEndpoint
{
  // Draws the game's random six-digit code and takes a place for it, or turns it away when the tables are full.
  public static (GameId, ProblemHttpResult?) Before(TablesFull full, HttpContext context)
  {
    var gameId = new GameId(Random.Shared.Next(100_000, 1_000_000));
    return (gameId, full.TurnAway(TableKind.Friends, gameId, context));
  }

  // [NotBody]: the code is Before's. Without it Wolverine reads a GameId from the query string.
  // A code already in use makes Polecat refuse the new stream, which Wolverine.HTTP 7 answers with 409 Conflict;
  // the client simply tries again.
  [WolverinePost("/api/games")]
  public static (Ok<CreateGameResponse>, IStartStream, GameChanged) Post([NotBody] GameId gameId)
  {
    var events = CreateGameDecider.Decide(new CreateGame(gameId));

    return (TypedResults.Ok(new CreateGameResponse(gameId.Value)),
      PolecatOps.StartStream<HossGame>(gameId.StreamKey, [.. events]),
      new GameChanged(gameId.Value));
  }
}
