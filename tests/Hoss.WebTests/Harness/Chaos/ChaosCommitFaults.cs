using System.Collections.Concurrent;
using Hoss.Domain;
using JasperFx;
using Polecat;
using Polecat.Services;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// Faults a game's commit just before Polecat writes it (<see cref="IDocumentSessionListener.BeforeSaveChangesAsync"/>,
/// the hook <c>Telemetry.GameMilestones</c> uses for its after-commit side): hold it (SQL Server slow or locked), fail it
/// with a database error (<see cref="ChaosDatabaseException"/>, SQL Server unreachable) or with the
/// <see cref="ConcurrencyException"/> an optimistic-concurrency conflict raises. Only sessions appending to that game's
/// stream are touched, whoever appends (an endpoint or a bot turn); other games and Wolverine's own storage carry on.
/// Or let the commit land and lose its answer (<see cref="LoseTheAnswer"/>): the connection drops once SQL Server has
/// committed, so the caller sees a database error for a save that is there. Counts every commit attempt per game, faulted
/// ones included.
/// </summary>
public sealed class ChaosCommitFaults : IDocumentSessionListener
{
  private readonly ConcurrentDictionary<string, ConcurrentQueue<ChaosHold>> _holds = new();
  private readonly ConcurrentDictionary<string, ChaosHold> _barriers = new();
  private readonly ConcurrentDictionary<string, (ChaosCountdown Countdown, Func<Exception> Create)> _failures = new();
  private readonly ConcurrentDictionary<string, ChaosCountdown> _lostAnswers = new();
  private readonly ConcurrentDictionary<string, int> _attempts = new();

  // Every hold handed out, reached or not: a reached hold has left its queue, and Clear must still let its commit go,
  // or it waits for good (#294: the reset lets it finish before deleting anything).
  private readonly ConcurrentQueue<ChaosHold> _issued = new();

  /// <summary>Holds the next commit to the game's stream until released.</summary>
  public ChaosHold Hold(int gameId)
  {
    var hold = new ChaosHold();
    _issued.Enqueue(hold);
    _holds.GetOrAdd(GameId.StreamKeyFor(gameId), _ => new()).Enqueue(hold);
    return hold;
  }

  /// <summary>
  /// Holds every commit to the game's stream until released (or failed) and lifted by <see cref="ReleaseAll"/>, rather
  /// than only the next commit. Used when the host is about to stop mid-commit so a concurrent tap cannot slip past and
  /// commit on the dying host.
  /// </summary>
  public ChaosHold HoldAll(int gameId)
  {
    var hold = new ChaosHold();
    _barriers[GameId.StreamKeyFor(gameId)] = hold;
    return hold;
  }

  /// <summary>Stops holding further commits to the game's stream; commits already waiting still see <paramref name="hold"/>'s outcome.</summary>
  public void ReleaseAll(int gameId, ChaosHold hold) =>
    _barriers.TryRemove(new KeyValuePair<string, ChaosHold>(GameId.StreamKeyFor(gameId), hold));

  /// <summary>The next <paramref name="times"/> commits to the game's stream fail as if SQL Server were unreachable.</summary>
  public void FailWithDatabaseError(int gameId, int times = 1) =>
    _failures[GameId.StreamKeyFor(gameId)] = (new ChaosCountdown(times), () => new ChaosDatabaseException($"Injected: the commit to game {gameId} failed"));

  /// <summary>The next <paramref name="times"/> commits to the game's stream lose an optimistic-concurrency race.</summary>
  public void FailWithConcurrencyConflict(int gameId, int times = 1) =>
    _failures[GameId.StreamKeyFor(gameId)] = (new ChaosCountdown(times), () => new ConcurrencyException($"Injected: game {gameId} was appended to concurrently"));

  /// <summary>
  /// The next <paramref name="times"/> commits to the game's stream land and then fail with a database error. Thrown from
  /// the store's own listeners, which Polecat calls before the session's, where Wolverine hands what the commit stored to
  /// its queues in memory: as when <c>CommitAsync</c> itself throws, those messages are in the database and nowhere else.
  /// </summary>
  public void LoseTheAnswer(int gameId, int times = 1) => _lostAnswers[GameId.StreamKeyFor(gameId)] = new ChaosCountdown(times);

  /// <summary>Commits to the game's stream that landed and were answered with an error by injection.</summary>
  public int LostAnswersFor(int gameId) => _lostAnswers.TryGetValue(GameId.StreamKeyFor(gameId), out var lost) ? lost.Fired : 0;

  /// <summary>Commits to the game's stream that reached Polecat (faulted ones included).</summary>
  public int AttemptsFor(int gameId) => _attempts.GetValueOrDefault(GameId.StreamKeyFor(gameId));

  /// <summary>Commits to the game's stream that failed by injection.</summary>
  public int FailuresFor(int gameId) => _failures.TryGetValue(GameId.StreamKeyFor(gameId), out var f) ? f.Countdown.Fired : 0;

  public void Clear()
  {
    foreach (var hold in _barriers.Values)
      hold.Release();
    _barriers.Clear();
    while (_issued.TryDequeue(out var hold))
      hold.Release();
    _holds.Clear();
    _failures.Clear();
    _lostAnswers.Clear();
    _attempts.Clear();
  }

  public async Task BeforeSaveChangesAsync(IDocumentSession session, CancellationToken token)
  {
    foreach (var key in session.PendingChanges.Streams.Select(s => s.Key).OfType<string>().Distinct())
    {
      _attempts.AddOrUpdate(key, 1, (_, n) => n + 1);
      if (_barriers.TryGetValue(key, out var barrier))
        await barrier.WaitAsync(token);
      if (_holds.TryGetValue(key, out var holds) && holds.TryDequeue(out var hold))
        await hold.WaitAsync(token);
      if (_failures.TryGetValue(key, out var failure) && failure.Countdown.TryFire())
        throw failure.Create();
    }
  }

  public Task AfterCommitAsync(IDocumentSession session, IChangeSet commit, CancellationToken token)
  {
    foreach (var key in commit.GetEvents().Select(e => e.StreamKey).OfType<string>().Distinct())
      if (_lostAnswers.TryGetValue(key, out var lost) && lost.TryFire())
        throw new ChaosDatabaseException($"Injected: the commit to {key} landed, and its answer was lost");
    return Task.CompletedTask;
  }
}
