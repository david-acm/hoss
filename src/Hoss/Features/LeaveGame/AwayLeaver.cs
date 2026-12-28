using Hoss.Domain;
using Hoss.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wolverine.Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.LeaveGame;

/// <summary>
/// Leaves the game for a player who was away too long (<see cref="AwaySeats"/>): the button's own decider
/// (<see cref="LeaveGameDecider"/>), the event it stores and the push after it. No request carries this move, so it goes through
/// Wolverine's outbox by hand; not as a message of its own, which a previous version could not handle during a deploy
/// (docs/deploy-overlap.md).
/// </summary>
public sealed partial class AwayLeaver(IServiceScopeFactory scopes, TurnMetrics turns, ILogger<AwayLeaver> log)
{
  /// <summary>A lost race with another move, or a database that blinks: tried again after each of these.</summary>
  private static readonly TimeSpan[] Pauses = GameMessageRetries.Cooldowns;

  public async Task<AwayEnd> LeaveAsync(int gameId, PlayerId player, CancellationToken ct)
  {
    try
    {
      for (var attempt = 0; ; attempt++)
      {
        try
        {
          return await TryAsync(gameId, player, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException && attempt < Pauses.Length)
        {
          await Task.Delay(Pauses[attempt], ct);
        }
      }
    }
    catch (OperationCanceledException)
    {
      return AwayEnd.Over;   // the host stops
    }
    catch (Exception e)
    {
      Failed(log, gameId, e);   // the seat stays taken, as it was before anyone counted
      return AwayEnd.Over;
    }
  }

  private async Task<AwayEnd> TryAsync(int gameId, PlayerId player, CancellationToken ct)
  {
    await using var scope = scopes.CreateAsyncScope();
    var outbox = scope.ServiceProvider.GetRequiredService<IPolecatOutbox>();
    var session = outbox.Session!;
    var stream = await session.Events.FetchForWriting<HossGame>(GameId.StreamKeyFor(gameId), ct);
    if (stream.Aggregate is not { } game)
      return AwayEnd.Over;
    if (game.Stage == GameStage.Lobby)
      return AwayEnd.InTheLobby;

    var decided = LeaveGameDecider.Decide(new LeaveGame(player), game);
    if (decided.OfType<V1.PlayerLeft>().SingleOrDefault() is not { } left)
      return AwayEnd.Over;   // left already, or the game is won

    stream.AppendMany(decided);
    await outbox.PublishAsync(new GameChanged(gameId));
    await session.SaveChangesAsync(ct);
    turns.Record(game, decided);
    CountedAsLeft(log, gameId, left.Seat.Number);
    return AwayEnd.Over;
  }

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: seat {Seat} was left for its player, away too long")]
  private static partial void CountedAsLeft(ILogger logger, int gameId, int seat);

  [LoggerMessage(Level = LogLevel.Error, Message = "Game {GameId}: a player away too long could not be counted as left")]
  private static partial void Failed(ILogger logger, int gameId, Exception exception);
}
