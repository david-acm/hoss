using System.Collections.Concurrent;
using Polecat;
using Polecat.Logging;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// Fails a message handler's read of a game: the next <c>LoadAsync&lt;HossGame&gt;</c> of the push or bot-driver chain, or
/// the <c>[WriteAggregate]</c> load of a <c>BotTurn</c>, throws a <see cref="ChaosDatabaseException"/> from inside Polecat,
/// as a transient SQL error would. Scoped to one game and one chain, so the HTTP endpoints' reads (and other games) are
/// untouched.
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

  /// <summary>How many loads of the game by <paramref name="chain"/> failed by injection.</summary>
  public int FailuresFor(int gameId, ChaosChain chain) => _faults.TryGetValue((gameId, chain), out var f) ? f.Fired : 0;

  public void Clear() => _faults.Clear();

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
