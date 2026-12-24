using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Wolverine.Polecat;

namespace Hoss.Features;

/// <summary>
/// What an endpoint returns for a decider's answer: a rule broken is the 400 (<see cref="Rejected"/>), with nothing
/// appended and nobody told; otherwise the response, the events to append and the <see cref="GameChanged"/> to publish.
/// </summary>
public static class Move
{
  public static (Results<Ok<TResponse>, Rejected>, Events, GameChanged?) Answer<TResponse>(
    HossGame game, IReadOnlyList<object> decided, Func<HossGame, IReadOnlyList<object>, TResponse> respond) =>
    decided.OfType<IHossError>().FirstOrDefault() is { } error
      ? (new Rejected(game.GameId.Value, error), new Events(), null)
      : (TypedResults.Ok(respond(HossGame.Fold(game, decided), decided)), new Events(decided), new GameChanged(game.GameId.Value));
}
