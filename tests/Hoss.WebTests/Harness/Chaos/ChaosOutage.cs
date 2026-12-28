using System.Collections.Concurrent;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// The app unreachable from the players' side (#97): while an outage is on, every request through the fixture's ingress
/// (<see cref="ChaosAppFixture.Current"/>: the players' HTTP calls and their SignalR negotiates and polls) fails with
/// <see cref="HttpRequestException"/>, as a refused connection would. A player pinned to a host
/// (<c>Player(server: () =&gt; ...)</c>) is not affected, so a test can let one player move while another is cut off.
/// Records each refused request, so a test can wait for the hub client's reconnect attempts.
/// </summary>
public sealed class ChaosOutage
{
  private readonly ConcurrentQueue<string> _refused = new();
  private TaskCompletionSource _refusal = NewSignal();
  private volatile bool _on;
  private int _break;   // 1: the next negotiate gets through; 2: it did, and the request after it does not
  private int _broken;

  public bool IsOn => _on;

  /// <summary>Starts an outage; disposing the result ends it.</summary>
  public IDisposable Begin()
  {
    _on = true;
    return new End(this);
  }

  /// <summary>The paths of every refused request, in order.</summary>
  public IReadOnlyList<string> Refused => [.. _refused];

  /// <summary>How many SignalR connection attempts (negotiates) were refused: one per reconnect attempt.</summary>
  public int RefusedConnects => _refused.Count(p => p.EndsWith("/negotiate", StringComparison.Ordinal));

  /// <summary>Waits (within <see cref="ChaosHold.Patience"/> times <paramref name="patience"/>) until <paramref name="count"/> connection attempts were refused.</summary>
  public async Task RefusedConnectsAsync(int count, int patience = 1)
  {
    using var window = new CancellationTokenSource(ChaosHold.Patience * patience);
    while (RefusedConnects < count)
    {
      var next = Volatile.Read(ref _refusal).Task;
      if (RefusedConnects >= count)
        return;
      try
      {
        await next.WaitAsync(window.Token);
      }
      catch (OperationCanceledException) when (window.IsCancellationRequested)
      {
        throw new TimeoutException($"Only {RefusedConnects} of {count} connection attempts were made during the outage.");
      }
    }
  }

  /// <summary>
  /// The network cuts out in the middle of a connect, once: the next SignalR negotiate is answered, and the request after
  /// it, which would open the transport, is refused.
  /// </summary>
  public void BreakNextConnect() => Interlocked.Exchange(ref _break, 1);

  /// <summary>How many connects <see cref="BreakNextConnect"/> broke.</summary>
  public int BrokenConnects => Volatile.Read(ref _broken);

  internal bool Breaks(HttpRequestMessage request)
  {
    var path = request.RequestUri!.AbsolutePath;
    if (path.EndsWith("/hubs/game/negotiate", StringComparison.Ordinal))
      Interlocked.CompareExchange(ref _break, 2, 1);
    else if (request.Method == HttpMethod.Get && path.EndsWith("/hubs/game", StringComparison.Ordinal) && Interlocked.CompareExchange(ref _break, 0, 2) == 2)
    {
      Interlocked.Increment(ref _broken);
      return true;
    }
    return false;
  }

  public void Clear()
  {
    _on = false;
    _break = _broken = 0;
    _refused.Clear();
  }

  internal Exception Refuse(HttpRequestMessage request)
  {
    _refused.Enqueue(request.RequestUri!.AbsolutePath);
    Interlocked.Exchange(ref _refusal, NewSignal()).TrySetResult();
    return new HttpRequestException($"Injected: the app is unreachable ({request.Method} {request.RequestUri!.AbsolutePath})");
  }

  private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

  private sealed class End(ChaosOutage outage) : IDisposable
  {
    public void Dispose() => outage._on = false;
  }
}
