using System.Collections.Concurrent;
using Hoss.Domain;
using Hoss.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Polecat;
using Wolverine;

namespace Hoss;

/// <summary>
/// The way back for a table whose message was lost: after <see cref="GameMessageRetries"/> dead-letters a
/// <see cref="GameChanged"/> or a bot's turn (a database out for longer than the retries last), nothing else would ever move
/// that table until the next start's <see cref="Features.Bots.BotRecovery"/>. So the game is read again, less and less often,
/// for as long as the database is out, and once it answers a new <see cref="GameChanged"/> is sent: the players see the
/// table as it is, and the bot driver gives the bot that is due its turn.
/// </summary>
/// <remarks>
/// It works only while something is lost: no timer runs and nothing is read otherwise, and a lost message costs one read by
/// key at a time. It is a <see cref="GameChanged"/> and not the turn itself, so a bot still takes its thinking time and waits
/// for a learner's hold (<see cref="Features.Bots.LessonHolds"/>), and it repeats nothing: the push carries the current table,
/// and a turn sent twice is played once, whichever instance sends it (docs/decisions/0003-bots.md).
/// A message that fails while the database answers (a bug, or writes refused) is lost again: after
/// <see cref="MostResends"/> at one version of the table it is given up with an Error, and waits for the next move or start
/// as before. In memory: a host that stops forgets what it had lost, and the next one's start sends every due bot's turn.
/// </remarks>
public sealed partial class LostGameMessages(TimeProvider clock, Func<int, CancellationToken, Task<long?>> readVersion,
  Func<int, Task> sendAgain, ILogger<LostGameMessages> log, CancellationToken stopping)
{
  /// <summary>How long after a message is lost its game is first read; doubled each time, up to <see cref="LongestWait"/>.</summary>
  public static readonly TimeSpan FirstWait = TimeSpan.FromSeconds(2);

  public static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(30);

  /// <summary>How many times the same version of a table is sent again before it is given up: about ten minutes.</summary>
  public const int MostResends = 20;

  private readonly ConcurrentDictionary<int, bool> _waiting = new();
  private readonly ConcurrentDictionary<int, (long Version, int Times)> _sent = new();   // only games that ever lost a message

  /// <summary>Over the event store and the message bus, until the host stops.</summary>
  internal static LostGameMessages For(IServiceProvider services) => new(services.GetRequiredService<TimeProvider>(),
    async (gameId, ct) =>
    {
      await using var session = services.GetRequiredService<IDocumentStore>().QuerySession();
      return (await session.LoadAsync<HossGame>(GameId.StreamKeyFor(gameId), ct))?.Version;
    },
    async gameId =>
    {
      await using var scope = services.CreateAsyncScope();
      await scope.ServiceProvider.GetRequiredService<IMessageBus>().PublishAsync(new GameChanged(gameId));
    },
    services.GetRequiredService<ILogger<LostGameMessages>>(),
    services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping);

  /// <summary>A message of this game was dead-lettered. The push's and the driver's of one change are answered once.</summary>
  public void Lost(int gameId)
  {
    if (_waiting.TryAdd(gameId, true))
      _ = SendAgainAsync(gameId);
  }

  private async Task SendAgainAsync(int gameId)
  {
    try
    {
      for (var failures = 0; ; failures++)
      {
        await Task.Delay(Wait(failures), clock, stopping).ConfigureAwait(false);
        try
        {
          if (await readVersion(gameId, stopping).ConfigureAwait(false) is not { } version)
          {
            _sent.TryRemove(gameId, out _);
            return;   // the game is gone
          }

          var times = _sent.TryGetValue(gameId, out var sent) && sent.Version == version ? sent.Times : 0;
          if (times >= MostResends)
          {
            GivenUp(log, gameId, times);
            return;
          }

          if (times > 0)
            await Task.Delay(Wait(times), clock, stopping).ConfigureAwait(false);
          await sendAgain(gameId).ConfigureAwait(false);
          _sent[gameId] = (version, times + 1);
          SentAgain(log, gameId, times + 1);
          return;
        }
        catch (Exception e) when (!stopping.IsCancellationRequested)
        {
          if (failures == 0)
            StillOut(log, gameId, e);   // once, not at every read of a long outage
        }
      }
    }
    catch (Exception) when (stopping.IsCancellationRequested)
    {
      // The host stops: the next start sends every due bot's turn (BotRecovery).
    }
    finally
    {
      _waiting.TryRemove(gameId, out _);   // a message just sent takes seconds of retries to be lost again
    }
  }

  private static TimeSpan Wait(int tries)
  {
    var wait = FirstWait * Math.Pow(2, Math.Min(tries, 10));
    return wait < LongestWait ? wait : LongestWait;
  }

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId} lost a message and was sent its change again ({Times} at this version)")]
  private static partial void SentAgain(ILogger logger, int gameId, int times);

  [LoggerMessage(Level = LogLevel.Warning, Message = "Game {GameId} lost a message and cannot be read yet: it is tried again until it can")]
  private static partial void StillOut(ILogger logger, int gameId, Exception exception);

  [LoggerMessage(Level = LogLevel.Error, Message = "Game {GameId} keeps losing its messages, sent again {Times} times: it waits for its next move or the next start")]
  private static partial void GivenUp(ILogger logger, int gameId, int times);
}
