using Hoss.Domain;
using Microsoft.AspNetCore.Http.HttpResults;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.Rematch;

public static class RematchEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/rematch")]
  public static (Results<Ok<RematchResponse>, ProblemHttpResult>, Events, IStartStream?, GameChanged?) Post(
    int gameId,
    int playerId,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game) => throw new NotImplementedException();
}
