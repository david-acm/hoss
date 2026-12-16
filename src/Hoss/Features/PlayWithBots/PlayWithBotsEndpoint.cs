using Hoss.Domain;
using Hoss.Features.JoinGame;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Wolverine.Http;
using Wolverine.Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.PlayWithBots;

public static class PlayWithBotsEndpoint
{
  // A new stream with every event at once, so a dropped connection never leaves half a table. A random six-digit code,
  // as CreateGame draws: a collision is a 409 and the client tries again.
  [WolverinePost(PlayWithBots.Route)]
  public static (Results<Ok<JoinGameResponse>, ProblemHttpResult>, IPolecatOp?, GameChanged?) Post(PlayWithBots command, ILogger<Rejection> log)
    => throw new NotImplementedException();
}
