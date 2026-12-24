using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;
using Wolverine.Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.PlayCard;

public static class PlayCardEndpoint
{
  /// <summary>The request: who plays at which table comes from the route, the card from the body.</summary>
  public record Request([FromRoute] int GameId, [FromRoute] int PlayerId, [FromBody] CardRequest Body)
  {
    public PlayCard Command => new(new PlayerId(PlayerId), Body.Card);
  }

  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  [WolverinePost("/api/games/{gameId:int}/players/{playerId:int}/cards")]
  public static (Results<Ok<PlayCardResponse>, Rejected>, Events, GameChanged?) Post(
    [AsParameters] Request request,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game) =>
    Move.Answer(game, PlayCardDecider.Decide(request.Command, game), (after, events) => Response(request, after, events));

  private static PlayCardResponse Response(Request request, HossGame after, IReadOnlyList<object> events) => new(
    request.GameId, request.PlayerId, request.Body.Card, after.Stage, after.CurrentSeat?.Number,
    events.OfType<V1.TrickWon>().SingleOrDefault()?.Seat.Number,
    events.OfType<V1.HandScored>().SingleOrDefault()?.Points,
    after.Scores.NorthSouth, after.Scores.EastWest, after.Winner);
}
