using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;
using Wolverine.Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.ChangeBotLevel;

public static class ChangeBotLevelEndpoint
{
  /// <summary>The request: who asks at which table comes from the route, the bot's seat and new level from the body.</summary>
  public record Request([FromRoute] int GameId, [FromRoute] int PlayerId, [FromBody] ChangeBotLevelRequest Body)
  {
    public ChangeBotLevel Command => new(new PlayerId(PlayerId), Body.Seat, Body.Level);
  }

  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/bot-level")]
  public static (Results<Ok<ChangeBotLevelResponse>, Rejected>, Events, GameChanged?) Post(
    [AsParameters] Request request,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game) =>
    Move.Answer(game, ChangeBotLevelDecider.Decide(request.Command, game), (_, events) =>
    {
      var changed = events.OfType<V1.BotTookSeat>().Single();
      return new ChangeBotLevelResponse(request.GameId, changed.Seat.Number, changed.Name, changed.Level);
    });
}
