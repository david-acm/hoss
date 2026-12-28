using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;
using Wolverine.Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.AddBot;

public static class AddBotEndpoint
{
  /// <summary>The request: who asks at which table comes from the route, the bot's team and level from the body.</summary>
  public record Request([FromRoute] int GameId, [FromRoute] int PlayerId, [FromBody] AddBotRequest Body)
  {
    public AddBot Command => new(new PlayerId(PlayerId), Body.Team, Body.Level);
  }

  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/bots")]
  public static (Results<Ok<AddBotResponse>, Rejected>, Events, GameChanged?) Post(
    [AsParameters] Request request,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game) =>
    Move.Answer(game, AddBotDecider.Decide(request.Command, game), (_, events) =>
    {
      var seated = events.OfType<V1.BotSeated>().Single();
      return new AddBotResponse(request.GameId, seated.PlayerId.Value, seated.Team, seated.Seat.Number, seated.Name, seated.Level);
    });
}
