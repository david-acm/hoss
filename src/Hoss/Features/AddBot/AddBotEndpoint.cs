using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Wolverine.Http;
using Wolverine.Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.AddBot;

public static class AddBotEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/bots")]
  public static (Results<Ok<AddBotResponse>, ProblemHttpResult>, Events, GameChanged?) Post(
    int gameId,
    int playerId,
    AddBotRequest request,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game,
    ILogger<Rejection> log)
  {
    var events = AddBotDecider.Decide(new AddBot(new PlayerId(playerId), request.Team, request.Level), game);
    if (Rejection.From(events, gameId, log) is { } problem)
      return (problem, new Events(), null);

    var seated = events.OfType<V1.BotSeated>().Single();
    return (TypedResults.Ok(new AddBotResponse(gameId, seated.PlayerId.Value, seated.Team, seated.Seat.Number, seated.Name, seated.Level)),
      new Events(events), new GameChanged(gameId));
  }
}
