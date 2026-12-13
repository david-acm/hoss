using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Polecat;
using Polecat.Logging;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// Fails a message handler's read of a game: the next <c>LoadAsync&lt;HossGame&gt;</c> of the push or bot-driver chain, or
/// the <c>[WriteAggregate]</c> load of a <c>BotTurn</c>, throws a <see cref="ChaosDatabaseException"/> from inside Polecat,
/// as a transient SQL error would. Scoped to one game and one chain, so the HTTP endpoints' reads (and other games) are
/// untouched. <see cref="FailRead"/> is the exception: it fails one viewer's <c>GET /api/games/{id}</c> (a page's
/// refresh), and only that.
/// </summary>
/// <remarks>
/// Not a decorated <see cref="IQuerySession"/> registration, as first planned: Wolverine's codegen never resolves the
/// handlers' sessions from the container (it opens them through <c>OutboxedSessionFactory</c>, see
/// <c>src/Hoss.Web/Internal/Generated</c>), so a decorator would never be called. Instead the chain's chaos middleware
/// gives the handler's own session a session logger (<see cref="IQuerySession.Logger"/>, replaceable per session) that
/// throws before the next SQL command on the game's snapshot runs. Holding that load is the notification gate's job
/// (<see cref="ChaosNotificationGates"/>, <see cref="ChaosBotGates"/>): it waits at the same point, before anything is read.
/// </remarks>
public sealed class ChaosLoadFaults
{
  private readonly ConcurrentDictionary<(int GameId, ChaosChain Chain), ChaosCountdown> _faults = new();

  /// <summary>The next <paramref name="times"/> loads of the game by <paramref name="chain"/> fail.</summary>
  public void Fail(int gameId, ChaosChain chain, int times = 1) => _faults[(gameId, chain)] = new ChaosCountdown(times);

  /// <summary>
  /// The next <paramref name="times"/> reads of the game through <c>GET /api/games/{id}?playerId=</c><paramref name="viewer"/>
  /// fail (<see cref="ChaosChain.Read"/>): one page's refresh, not the other players' reads of the same push.
  /// </summary>
  public void FailRead(int gameId, int viewer, int times = 1) => _reads[(gameId, viewer)] = new ChaosCountdown(times);

  /// <summary>How many reads of the game by <paramref name="viewer"/> failed by injection.</summary>
  public int ReadFailuresFor(int gameId, int viewer) => _reads.TryGetValue((gameId, viewer), out var f) ? f.Fired : 0;

  private readonly ConcurrentDictionary<(int GameId, int Viewer), ChaosCountdown> _reads = new();

  /// <summary>How many loads of the game by <paramref name="chain"/> failed by injection.</summary>
  public int FailuresFor(int gameId, ChaosChain chain) => _faults.TryGetValue((gameId, chain), out var f) ? f.Fired : 0;

  public void Clear()
  {
    _faults.Clear();
    _reads.Clear();
  }

  /// <summary>
  /// The <see cref="ChaosChain.Read"/> seam, on the store: every session's logger is wrapped, and the wrapper arms itself
  /// only inside a <c>GET /api/games/{id}</c> request (marked by <see cref="ReadMiddleware"/>), so no other read is touched.
  /// </summary>
  internal IPolecatLogger StoreLogger(IPolecatLogger inner) => new ReadFaults(this, inner);

  /// <summary>Marks a <c>GET /api/games/{id}</c> request with its game for <see cref="StoreLogger"/>.</summary>
  internal IStartupFilter ReadMiddleware() => new ReadFilter();

  private static readonly AsyncLocal<(int GameId, int Viewer)?> ReadingGame = new();

  private sealed class ReadFilter : IStartupFilter
  {
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
      app.Use(async (context, call) =>
      {
        var segments = context.Request.Path.Value?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
        var read = HttpMethods.IsGet(context.Request.Method) && segments is ["api", "games", var id] && int.TryParse(id, out var gameId)
                   && int.TryParse(context.Request.Query["playerId"], out var viewer)
          ? (gameId, viewer)
          : ((int, int)?)null;
        ReadingGame.Value = read;
        await call(context);
      });
      next(app);
    };
  }

  private sealed class ReadFaults(ChaosLoadFaults faults, IPolecatLogger inner) : IPolecatLogger
  {
    public IPolecatSessionLogger StartSession(IQuerySession session)
    {
      var logger = inner.StartSession(session);
      return ReadingGame.Value is { } read && faults._reads.TryGetValue(read, out var countdown)
        ? new FailingLoad(logger, countdown, $"Injected: player {read.Viewer}'s GET could not load game {read.GameId}")
        : logger;
    }
  }

  internal void Arm(ChaosChain chain, int gameId, IQuerySession session)
  {
    if (_faults.TryGetValue((gameId, chain), out var countdown))
      session.Logger = new FailingLoad(session.Logger, countdown, $"Injected: {chain} could not load game {gameId}");
  }

  /// <summary>Wraps the session's own logger; throws on the first command that reads the game, if the countdown allows.</summary>
  private sealed class FailingLoad(IPolecatSessionLogger inner, ChaosCountdown countdown, string message) : IPolecatSessionLogger
  {
    private bool _done;

    public void OnBeforeExecute(string commandText)
    {
      if (!_done && ReadsTheGame(commandText))
      {
        _done = true;   // one failure per handler run at most; a retry opens a new session
        if (countdown.TryFire())
          throw new ChaosDatabaseException(message);
      }

      inner.OnBeforeExecute(commandText);
    }

    public void LogSuccess(string commandText) => inner.LogSuccess(commandText);

    public void LogFailure(string commandText, Exception ex) => inner.LogFailure(commandText, ex);

    public void RecordSavedChanges(IDocumentSession session) => inner.RecordSavedChanges(session);

    private static bool ReadsTheGame(string commandText) =>
      commandText.Contains("hossgame", StringComparison.OrdinalIgnoreCase) || commandText.Contains("pc_events", StringComparison.OrdinalIgnoreCase)
      || commandText.Contains("pc_streams", StringComparison.OrdinalIgnoreCase);
  }
}
