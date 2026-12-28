using Hoss.Domain;
using Hoss.Features.JoinGame;
using Hoss.Tables;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Wolverine.Http;
using Wolverine.Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.PlayWithBots;

public static class PlayWithBotsEndpoint
{
  // A new stream with every event at once, so a dropped connection never leaves half a table. A random six-digit code,
  // as CreateGame draws: a collision is a 409 and the client tries again.
  [WolverinePost(PlayWithBots.Route)]
  public static (Results<Ok<JoinGameResponse>, Rejected, ProblemHttpResult>, IPolecatOp?, GameChanged?) Post(PlayWithBots command, TablesFull full, HttpContext context)
  {
    var gameId = new GameId(Random.Shared.Next(100_000, 1_000_000));
    var token = SeatToken.New();
    var events = PlayWithBotsDecider.Decide(command, gameId, SeatToken.Hash(token));
    if (Rejected.From(events, gameId.Value) is { } rejected)
      return (rejected, null, null);
    if (full.TurnAway(TableKind.Bots, gameId, context) is { } turnedAway)
      return (turnedAway, null, null);

    var joined = events.OfType<V2.PlayerJoinedV2>().Single();
    return (TypedResults.Ok(new JoinGameResponse(gameId.Value, joined.PlayerId.Value, joined.Team, joined.Seat.Number, token)),
      PolecatOps.StartStream<HossGame>(gameId.StreamKey, [.. events]),
      new GameChanged(gameId.Value));
  }
}
