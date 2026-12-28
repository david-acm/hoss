using Hoss.Domain;
using Hoss.Features.ReturnToSeat;
using Hoss.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wolverine.Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.LeaveGame;

/// <summary>
/// Leaves the game for a player who was away too long, and takes the seat back when they return (<see cref="AwaySeats"/>): the
/// buttons' own deciders (<see cref="LeaveGameDecider"/>, <see cref="ReturnToSeatDecider"/>), the events they store and the push
/// after it. No request carries these moves, so they go through Wolverine's outbox by hand; not as messages of their own, which a
/// previous version could not handle during a deploy (docs/deploy-overlap.md).
/// </summary>
public sealed partial class AwayLeaver(IServiceScopeFactory scopes, TurnMetrics turns, ILogger<AwayLeaver> log)
{
  /// <summary>A lost race with another move, or a database that blinks: tried again after each of these.</summary>
  private static readonly TimeSpan[] Pauses = GameMessageRetries.Cooldowns;

  public async Task<AwayEnd> LeaveAsync(int gameId, PlayerId player, CancellationToken ct)
  {
    var end = AwayEnd.Over;
    var stored = await KeepTryingAsync(gameId, "left", game =>
    {
      end = game.Stage == GameStage.Lobby ? AwayEnd.InTheLobby : AwayEnd.Over;
      return end == AwayEnd.InTheLobby ? [] : LeaveGameDecider.Decide(new LeaveGame(player), game);
    }, ct);
    if (stored.OfType<V1.PlayerLeft>().SingleOrDefault() is not { } left)
      return end;

    CountedAsLeft(log, gameId, left.Seat.Number);
    return AwayEnd.Left;
  }

  /// <summary>
  /// The player is back: the seat is theirs again. Not one a bot has taken meanwhile: the player sees that it plays for them,
  /// and COME BACK TO YOUR SEAT asks it to step out.
  /// </summary>
  public async Task ComeBackAsync(int gameId, PlayerId player, CancellationToken ct)
  {
    var stored = await KeepTryingAsync(gameId, "back", game =>
      game.Player(player) is { Left: true, Bot: null } ? ReturnToSeatDecider.Decide(new ReturnToSeat.ReturnToSeat(player), game) : [], ct);
    if (stored.OfType<V1.PlayerReturned>().SingleOrDefault() is { } returned)
      CountedAsBack(log, gameId, returned.Seat.Number);
  }

  /// <summary>What was stored: nothing when there is nothing to do, the host stops or the store stays down (logged).</summary>
  private async Task<IReadOnlyList<object>> KeepTryingAsync(int gameId, string outcome, Func<HossGame, IReadOnlyList<object>> decide, CancellationToken ct)
  {
    try
    {
      for (var attempt = 0; ; attempt++)
      {
        try
        {
          return await TryAsync(gameId, decide, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException && attempt < Pauses.Length)
        {
          await Task.Delay(Pauses[attempt], ct);
        }
      }
    }
    catch (OperationCanceledException)
    {
      return [];   // the host stops
    }
    catch (Exception e)
    {
      Failed(log, gameId, outcome, e);   // the seat stays as it was
      return [];
    }
  }

  private async Task<IReadOnlyList<object>> TryAsync(int gameId, Func<HossGame, IReadOnlyList<object>> decide, CancellationToken ct)
  {
    await using var scope = scopes.CreateAsyncScope();
    var outbox = scope.ServiceProvider.GetRequiredService<IPolecatOutbox>();
    var session = outbox.Session!;
    var stream = await session.Events.FetchForWriting<HossGame>(GameId.StreamKeyFor(gameId), ct);
    if (stream.Aggregate is not { } game)
      return [];
    var decided = decide(game);
    if (decided.Count == 0 || decided.Any(e => e is IHossError))
      return [];   // nothing to do: left or back already, or the game is won

    stream.AppendMany(decided);
    await outbox.PublishAsync(new GameChanged(gameId));
    await session.SaveChangesAsync(ct);
    turns.Record(game, decided);
    return decided;
  }

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: seat {Seat} was left for its player, away too long")]
  private static partial void CountedAsLeft(ILogger logger, int gameId, int seat);

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: seat {Seat} is its player's again, back from being away")]
  private static partial void CountedAsBack(ILogger logger, int gameId, int seat);

  [LoggerMessage(Level = LogLevel.Error, Message = "Game {GameId}: a player away too long could not be counted as {Outcome}")]
  private static partial void Failed(ILogger logger, int gameId, string outcome, Exception exception);
}
