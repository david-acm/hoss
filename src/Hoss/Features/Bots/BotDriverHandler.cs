using Hoss.Domain;
using Microsoft.Extensions.Options;
using Polecat;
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

  public static async Task<BotTurn?> Handle(GameChanged message, IQuerySession session, IOptions<BotSettings> settings, BotPace pace, LessonHolds holds, SummaryReadiness readiness, CancellationToken ct)
  {
    var game = await session.LoadAsync<HossGame>(GameId.StreamKeyFor(message.GameId), ct);
    if (game is null || BotTurn.Due(game) is not { } turn)
      return null;

    var delay = BotTurn.DelayFor(game, settings.Value, pace);
    if (delay > TimeSpan.Zero)
    {
      if (game.Stage == GameStage.ReadyToDeal && game.HandNumber > 0)
        await readiness.WaitForDealDelayAsync(message.GameId, game.HandNumber, delay, ct);
      else
        await Task.Delay(delay, ct);
    }
    await holds.WaitAsync(message.GameId, ct);   // a learner reading the coach holds the bots (LessonHolds)
    return turn;
  }
}
