using Hoss.Domain;
using Hoss.Telemetry;
using Microsoft.Extensions.Options;
using Polecat;
using Wolverine;
using Wolverine.Attributes;

namespace Hoss.Features.Bots;

/// <summary>
/// Beside the realtime push: after every committed <see cref="GameChanged"/> it reloads the game and, when a
/// bot is to move, waits the bot's thinking time (<see cref="BotSettings"/>) and sends that bot's
/// <see cref="BotTurn"/>. Nothing is sent while a human is to move, so a game with bots waits for its
/// humans as any game does. A LEARN TO PLAY table the learner holds (<see cref="LessonHolds"/>) sends its turn when the
/// hold ends.
/// </summary>
/// <remarks>
/// The wait happens here rather than through Wolverine's scheduled delivery: a message scheduled from a
/// transactional handler is stored and only picked up by the inbox poll, seconds later. Waiting here costs
/// a slot on this handler's own queue (<see cref="Queue"/>), which allows many at once. A turn the wait
/// overtook (someone moved meanwhile) is dropped by <see cref="BotTurnHandler"/>.
/// </remarks>
[StickyHandler(Queue)]
public static class BotDriverHandler
{
  public const string Queue = "bots";

  public static async Task<BotTurn?> Handle(GameChanged message, IQuerySession session, IOptions<BotSettings> settings, BotPace pace, LessonHolds holds, SummaryReadiness readiness, BotMetrics metrics, Envelope envelope, CancellationToken ct)
  {
    metrics.QueueWaited(BotMetrics.GameChangedMessage, envelope.SentAt);   // a full bots queue holds the change back
    var game = await session.LoadAsync<HossGame>(GameId.StreamKeyFor(message.GameId), ct);
    if (game is null || BotTurn.Due(game) is not { } turn)
      return null;

    var delay = BotTurn.DelayFor(game, settings.Value, pace);
    // When the bot means to move: the change's send time plus its thinking time (none if the envelope carries no time).
    DateTimeOffset? dueAt = envelope.SentAt == default ? null : envelope.SentAt + delay;
    if (delay > TimeSpan.Zero)
    {
      if (game.Stage == GameStage.ReadyToDeal && game.HandNumber > 0)
        await readiness.WaitForDealDelayAsync(message.GameId, game.HandNumber, delay, ct);
      else
        await Task.Delay(delay, ct);
    }
    if (metrics.Now < dueAt)
      dueAt = metrics.Now;   // woken early on purpose (every person closed the hand summary): not late from here

    var heldFrom = metrics.Now;
    await holds.WaitAsync(message.GameId, ct);   // a learner reading the coach holds the bots (LessonHolds)
    return turn with { DueAt = dueAt + (metrics.Now - heldFrom) };   // a hold is the learner's time, not lateness
  }
}
