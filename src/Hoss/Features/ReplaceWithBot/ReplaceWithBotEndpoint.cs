using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;
using Wolverine.Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.ReplaceWithBot;

public static class ReplaceWithBotEndpoint
{
  /// <summary>The request: who asks at which table comes from the route, the seat and the bot's level from the body.</summary>
  public record Request([FromRoute] int GameId, [FromRoute] int PlayerId, [FromBody] ReplaceWithBotRequest Body)
  {
    public ReplaceWithBot Command => new(new PlayerId(PlayerId), Body.Seat, Body.Level);
  }

  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/replace-with-bot")]
  public static (Results<Ok<ReplaceWithBotResponse>, Rejected>, Events, GameChanged?) Post(
    [AsParameters] Request request,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game) =>
    Move.Answer(game, ReplaceWithBotDecider.Decide(request.Command, game), (_, events) =>
    {
      var took = events.OfType<V1.BotTookSeat>().Single();
      return new ReplaceWithBotResponse(request.GameId, took.Seat.Number, took.Name, took.Level);
    });
}
