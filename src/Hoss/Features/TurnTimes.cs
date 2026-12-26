using Hoss.Domain;
using Hoss.Telemetry;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features;

/// <summary>
/// Wolverine middleware: records how long the turn took once the move is saved, so a move that lost a race (409) is not
/// counted. <c>game</c> is the game as it was before the move; a rejected move has no events, so it records nothing.
/// A person's time so includes the save (milliseconds); a bot's, recorded by <c>BotTurnHandler</c>, ends just before its own.
/// </summary>
public static class TurnTimes
{
  /// <summary>Every endpoint that writes to a game; <see cref="TurnMetrics"/> skips the events that are not a turn.</summary>
  public static bool Times(HttpChain chain) =>
    chain.Method.Method.GetParameters().Any(p => p.ParameterType == typeof(HossGame) && p.IsDefined(typeof(WriteAggregateAttribute), true));

  public static void AfterCommit(HossGame game, Events events, TurnMetrics turns) => turns.Record(game, events);
}
