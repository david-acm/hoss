using Hoss.Features;
using Hoss.Features.Bots;
using JasperFx;
using JasperFx.CodeGeneration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Configuration;
using Wolverine.ErrorHandling;
using Wolverine.Runtime;
using Wolverine.Runtime.Handlers;

namespace Hoss;

/// <summary>
/// #91: the error policy of the messages that follow a commit, <see cref="GameChanged"/> (the push and the bot driver)
/// and <see cref="BotTurn"/>. Without it, one transient failure (a SQL blip on the snapshot load, a failed send) dead-
/// lettered the message at once: the other players never heard of the change, and a due bot never moved, so the table
/// stalled for good. Two immediate retries absorb a blip, three cooled-down ones a short outage; only then is the
/// message dead-lettered, with one Error line naming its game, and <see cref="LostGameMessages"/> sends that game's change
/// again once the database answers.
/// </summary>
/// <remarks>
/// Retrying is safe because every one of these handlers is idempotent on what is stored, not on the message: the push
/// reloads the snapshot each attempt (a late or repeated push carries the current table, and <c>GameSession</c> drops a
/// view older than the one it shows); the driver reloads and sends a turn only if a bot is still due; a
/// <see cref="BotTurn"/> whose stream moved on is dropped by <see cref="BotTurnHandler"/>, and a failed attempt appended
/// nothing (its transaction rolled back). A cancelled run (the host stopping) has not failed: it goes back to its
/// durable queue, which the stopping node hands to the next one, instead of burning the retries on a dead token.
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
        .Then.MoveToErrorQueue()
        .And(DeadLetteredAsync, "Log the dead-lettered message at Error with its game, and have the game sent its change again");
    }
  }

  private static ValueTask DeadLetteredAsync(IWolverineRuntime runtime, IEnvelopeLifecycle lifecycle, Exception ex)
  {
    var message = lifecycle.Envelope?.Message;
    var gameId = message switch
    {
      GameChanged changed => changed.GameId,
      BotTurn turn => turn.GameId,
      _ => (int?)null,
    };
    runtime.Services.GetRequiredService<ILogger<GameMessageRetries>>().LogError(ex,
      "{MessageType} for game {GameId} was dead-lettered after {Attempts} attempts",
      message?.GetType().Name, gameId, lifecycle.Envelope?.Attempts);
    if (gameId is { } lost)
      runtime.Services.GetRequiredService<LostGameMessages>().Lost(lost);
    return ValueTask.CompletedTask;
  }
}
