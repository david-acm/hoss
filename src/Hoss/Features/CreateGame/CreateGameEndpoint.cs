using Hoss.Domain;
using Hoss.Tables;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.CreateGame;

public static class CreateGameEndpoint
{
  // A random six-digit code. A collision makes Polecat refuse the new stream, which Wolverine.HTTP 7
  // answers with 409 Conflict; the client simply tries again.
  [WolverinePost("/api/games")]
  public static (Results<Ok<CreateGameResponse>, ProblemHttpResult>, IStartStream?, GameChanged?) Post(TablesFull full, HttpContext context)
  {
    var gameId = new GameId(Random.Shared.Next(100_000, 1_000_000));
    if (full.TurnAway(TableKind.Friends, gameId, context) is { } turnedAway)
      return (turnedAway, null, null);

    var events = CreateGameDecider.Decide(new CreateGame(gameId));

    return (TypedResults.Ok(new CreateGameResponse(gameId.Value)),
      PolecatOps.StartStream<HossGame>(gameId.StreamKey, [.. events]),
      new GameChanged(gameId.Value));
  }
}
