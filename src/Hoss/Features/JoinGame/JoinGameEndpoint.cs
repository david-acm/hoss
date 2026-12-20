using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Wolverine.Http;
using Wolverine.Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.JoinGame;

public static class JoinGameEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players")]
  public static (Results<Ok<JoinGameResponse>, ProblemHttpResult>, Events, GameChanged?) Post(
    int gameId,
    JoinGame command,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game,
    ILogger<Rejection> log)
  {
    // The token is the seat's secret: drawn here, handed to the player once, and only its hash is stored.
    var token = SeatToken.New();
    var events = JoinGameDecider.Decide(command, SeatToken.Hash(token), game);
    if (Rejection.From(events, gameId, log) is { } problem)
      return (problem, new Events(), null);

    var joined = events.OfType<V2.PlayerJoinedV2>().Single();
    return (TypedResults.Ok(new JoinGameResponse(gameId, joined.PlayerId.Value, joined.Team, joined.Seat.Number, token)),
      new Events(events), new GameChanged(gameId));
  }
}
