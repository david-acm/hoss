using Hoss.Domain;
using Hoss.Telemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.DealHand;

public static class DealHandEndpoint
{
  public static string StreamId(int gameId) => GameId.StreamKeyFor(gameId);

  // The dealer is named in the body, not the route, so the seat check is this endpoint's own Before.
  public static ProblemDetails Before(DealHand command, HossGame? game,
    [FromHeader(Name = SeatToken.Header)] string? seatToken) =>
    SeatGuard.Check(game, command.PlayerId, seatToken);

  // The shuffle is the only randomness, so it happens here (Shuffler is method-injected) and the decider
  // gets the shuffled deck.
  [WolverinePost("/api/games/{gameId:int}/hands")]
  public static (Results<Ok<DealHandResponse>, ProblemHttpResult>, Events, GameChanged?) Post(
    int gameId,
    DealHand command,
    Shuffler shuffler,
    [WriteAggregate(FromMethod = nameof(StreamId))] HossGame game,
    TurnMetrics turns,
    ILogger<Rejection> log)
  {
    var events = DealHandDecider.Decide(command, shuffler.Shuffle(Deck.All), game);
    if (Rejection.From(events, gameId, log) is { } problem)
      return (problem, new Events(), null);

    turns.Record(game, events);
    var after = HossGame.Fold(game, events);
    return (TypedResults.Ok(new DealHandResponse(gameId, after.HandNumber, after.Dealer!.Value.Number, after.CurrentSeat!.Value.Number)),
      new Events(events), new GameChanged(gameId));
  }
}
