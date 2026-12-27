using Hoss.Domain;
using Hoss.Domain.Bots;
using Hoss.Features.DealHand;
using Hoss.Features.PlaceBid;
using Hoss.Telemetry;
using JasperFx;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Polecat;
using Wolverine.Runtime;
using Wolverine.Runtime.Handlers;

namespace Hoss.Features.Bots;

/// <summary>
/// Plays a scheduled <see cref="BotTurn"/>: reloads the game, drops the turn if anything happened since it
/// was scheduled, lets <see cref="BotBrain"/> pick the move from the bot's own <see cref="BotView"/>, and
/// runs it through the same decider a human's request runs (<see cref="BotMoves"/>). The events append like
/// any slice's and cascade <see cref="GameChanged"/>, which pushes the table and schedules the next bot.
/// </summary>
public static class BotTurnHandler
{
  /// <summary>
  /// A human (or another turn) wrote to the stream first: drop the turn, the next GameChanged reschedules. That race is
  /// routine, so Wolverine's "failed to process" line for a bot turn is a Warning, not an Error (#95). A turn that
  /// really fails still ends in the error queue, which Wolverine logs at Error.
  /// The race is dropped on every attempt (#402): Wolverine's <c>Discard()</c> covers the first attempt only, so a turn
  /// that failed once (a SQL blip, <see cref="GameMessageRetries"/>) and then lost the race on its retry was
  /// dead-lettered.
  /// </summary>
  public static void Configure(HandlerChain chain)
  {
    chain.OnException<ConcurrencyException>().ContinueWith(DropLostRace.Instance);
    chain.FailureLogLevel = LogLevel.Warning;
  }

  /// <summary>Discards the turn, whichever attempt it was: <c>ContinueWith</c> applies a source on every attempt.</summary>
  private sealed class DropLostRace : IContinuationSource
  {
    public static readonly DropLostRace Instance = new();

    public string Description => "Discard the bot turn: the stream moved past it";

    public IContinuation Build(Exception ex, Envelope envelope) => new DiscardEnvelope(ex);
  }

  public static (Events, GameChanged?) Handle(
    BotTurn turn,
    [WriteAggregate(nameof(BotTurn.StreamKey))] HossGame game,
    Shuffler shuffler,
    BotMetrics bots,
    HossAnswerTime answerTime,
    Envelope envelope,
    ILogger<BotTurn> logger)
  {
    System.Diagnostics.Activity.Current?.SetTag(Telemetry.Tags.GameId, turn.GameId);   // find a game's bot turns in its traces
    bots.QueueWaited(BotMetrics.BotTurnMessage, envelope.SentAt);
    var stale = game.Version != turn.Version || (BotTurn.Due(game) ?? BotTurn.TimeUp(game))?.Seat != turn.Seat;
    bots.TurnStarted(turn.DueAt, game, turn.Seat, stale);
    if (stale)
      return (new Events(), null);

    var bot = game.Players.Single(p => p.Seat == turn.Seat);
    if (bot.Bot is null)   // a person's time to answer a Hoss is up
      return (new Events(PlaceBidDecider.TimeUp(game)), new GameChanged(turn.GameId));

    var move = BotBrain.Decide(BotView.For(game, turn.Seat)!, bot.Bot.Value, turn.Dice());
    var events = BotMoves.Run(move, bot.Id, game, shuffler, answerTime.Seconds);
    if (events.OfType<IHossError>().FirstOrDefault() is { } error)
    {
      // A strategy bug, never a player's doing: log it and leave the table as it is.
      logger.LogWarning("Bot {PlayerId} in game {GameId} made a move the rules reject: {Move} -> {Error}", bot.Id.Value, turn.GameId, move, error);
      return (new Events(), null);
    }

    return (new Events(events), new GameChanged(turn.GameId));
  }

  /// <summary>Times the turn once it is saved, as <see cref="TurnTimes"/> does a person's; a dropped or rejected one has no events.</summary>
  public static void AfterCommit(HossGame game, Events events, TurnMetrics turns) => turns.Record(game, events);
}
