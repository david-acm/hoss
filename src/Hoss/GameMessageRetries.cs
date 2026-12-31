using Hoss.Features;
using Hoss.Features.Bots;
using JasperFx;
using JasperFx.CodeGeneration;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Configuration;
using Wolverine.ErrorHandling;
using Wolverine.Persistence.Durability;
using Wolverine.Runtime.Handlers;

namespace Hoss;

/// <summary>
/// #91: the error policy of the messages that follow a commit, <see cref="GameChanged"/> (the push and the bot driver)
/// and <see cref="BotTurn"/>. Without it, one transient failure (a SQL blip on the snapshot load, a failed send) dead-
/// lettered the message at once: the other players never heard of the change, and a due bot never moved, so the table
/// stalled for good. Two immediate retries absorb a blip, three cooled-down ones a short outage; only then is the
/// message dead-lettered, with one Error line naming its game (<see cref="GivenUpGameMessages"/>), and
/// <see cref="LostGameMessages"/> sends that game's change again once the database answers.
/// </summary>
/// <remarks>
/// Retrying is safe because every one of these handlers is idempotent on what is stored, not on the message: the push
/// reloads the snapshot each attempt (a late or repeated push carries the current table, and <c>GameSession</c> drops a
/// view older than the one it shows); the driver reloads and sends a turn only if a bot is still due; a
/// <see cref="BotTurn"/> whose stream moved on is dropped by <see cref="BotTurnHandler"/>, and a failed attempt appended
/// nothing (its transaction rolled back). A cancelled run goes back to its durable queue, which a stopping node hands to the
/// next one, instead of burning the retries on a dead token. On a host that keeps running, a run is cancelled when a
/// database hangs for Wolverine's 60 s: the third such try is the last.
/// Only these handler chains: the HTTP endpoints keep Wolverine.HTTP's own handling (a conflict is a 409).
/// </remarks>
public sealed class GameMessageRetries : IHandlerPolicy
{
  internal static readonly TimeSpan[] Cooldowns = [TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(2)];

  public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
  {
    foreach (var chain in chains.Where(c => c.MessageType == typeof(GameChanged) || c.MessageType == typeof(BotTurn)))
    {
      chain.OnException<OperationCanceledException>().Requeue();
      chain.OnException<Exception>(e => e is not ConcurrencyException)   // BotTurnHandler discards a lost race itself, on any attempt (#402)
        .RetryTimes(2)
        .Then.RetryWithCooldown(Cooldowns)
        .Then.MoveToErrorQueue();
    }
  }
}

/// <summary>
/// Every <see cref="GameChanged"/> and <see cref="BotTurn"/> whose tries have run out, whatever ended them: one Error line
/// naming its game (in <see cref="GameMessageRetries"/>' category), and <see cref="LostGameMessages"/> told. An interceptor
/// and not an action on the rules above, because a rule's action runs only on the try it is written for: a third try that was
/// cancelled, or a try past the last rule, goes to the error queue by itself.
/// </summary>
/// <remarks>
/// Wolverine calls it just before it stores the dead letter. If that write fails too, the message is not dead-lettered but
/// tried again later, so the line says the tries ran out and not where the message is.
/// </remarks>
public sealed class GivenUpGameMessages(LostGameMessages lost, ILogger<GameMessageRetries> log) : IDeadLetterInterceptor
{
  public ValueTask<Exception?> BeforeStoreAsync(Envelope envelope, Exception? exception, CancellationToken cancellation)
  {
    var gameId = envelope.Message switch
    {
      GameChanged changed => changed.GameId,
      BotTurn turn => turn.GameId,
      _ => (int?)null,
    };
    if (gameId is { } game)
    {
      log.LogError(exception, "{MessageType} for game {GameId} was given up after {Attempts} attempts",
        envelope.Message?.GetType().Name, game, envelope.Attempts);
      lost.Lost(game);
    }
    return ValueTask.FromResult(exception);
  }
}
