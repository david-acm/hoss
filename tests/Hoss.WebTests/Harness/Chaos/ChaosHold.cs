namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// One held step of the system under test (a push, a handler, a commit, a response). <see cref="Reached"/> completes once
/// the step is waiting here; <see cref="Release"/> lets it go. Disposing releases it, so a test that holds in a
/// <c>using</c> (or releases in <c>finally</c>) never strands the host. A hold also ends when the waiting step's own
/// token is cancelled (its host stopping), which is how a restart or a kill meets a held step.
/// </summary>
public sealed class ChaosHold : IDisposable
{
  private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
  private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

  /// <summary>How long a test waits for a held step to arrive before it fails (a seam that never fires fails, never hangs).</summary>
  public static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

  /// <summary>Completes when the held step arrives and starts waiting; throws <see cref="TimeoutException"/> after <see cref="Patience"/>.</summary>
  public Task Reached => _reached.Task.WaitAsync(Patience);

  public bool IsReleased => _released.Task.IsCompleted;

  /// <summary>Whether the held step has arrived (a look, not a wait).</summary>
  public bool HasArrived => _reached.Task.IsCompleted;

  /// <summary>Completes when the held step arrives; throws <see cref="TimeoutException"/> after <paramref name="patience"/>.</summary>
  public Task ReachedWithin(TimeSpan patience) => _reached.Task.WaitAsync(patience);

  public void Release() => _released.TrySetResult();

  /// <summary>Ends the hold by failing every waiter (and any latecomer while the hold is active) with <paramref name="error"/>.</summary>
  public void Fail(Exception error)
  {
    if (_released.TrySetException(error))
      _ = _released.Task.Exception;
  }

  public void Dispose() => Release();

  internal Task WaitAsync(CancellationToken ct)
  {
    _reached.TrySetResult();
    return _released.Task.WaitAsync(ct);
  }
}

/// <summary>A fault that fires a set number of times, then lets everything through; counts what it threw.</summary>
internal sealed class ChaosCountdown(int times)
{
  private int _fired;

  public int Fired => Volatile.Read(ref _fired);

  public bool TryFire()
  {
    while (true)
    {
      var fired = Volatile.Read(ref _fired);
      if (fired >= times)
        return false;
      if (Interlocked.CompareExchange(ref _fired, fired + 1, fired) == fired)
        return true;
    }
  }
}

/// <summary>
/// The error the chaos seams throw where the database would: a transient <see cref="System.Data.Common.DbException"/>
/// (SqlException has no public constructor), so the code under test meets a database-shaped failure.
/// </summary>
public sealed class ChaosDatabaseException(string message) : System.Data.Common.DbException(message)
{
  public override bool IsTransient => true;
}

/// <summary>Which of the message-handler chains a seam targets: the two <c>GameChanged</c> handlers, or <c>BotTurn</c>.</summary>
public enum ChaosChain
{
  /// <summary><c>Realtime.GameChangedHandler</c>: reload the snapshot, push it to the game's group.</summary>
  Push,

  /// <summary><c>Features.Bots.BotDriverHandler</c> (queue <c>bots</c>): reload, wait the bot's delay, send its <c>BotTurn</c>.</summary>
  BotDriver,

  /// <summary><c>Features.Bots.BotTurnHandler</c>: load the stream for writing, play the bot's move, commit.</summary>
  BotTurn,
}
