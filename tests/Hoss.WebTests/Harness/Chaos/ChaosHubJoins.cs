using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// Fails the hub's <c>JoinGame(gameId)</c> (#97): the next calls for a game throw <see cref="HubException"/> on the
/// server, as a group add that failed would, so the client's connection is up but not in the game's group. Shared by
/// every host the fixture starts; each host's hub runs <see cref="Filter"/>. Counts every join per game. Can also hold a
/// join (the client waits inside <c>InvokeAsync</c>) and refuse the next connections outright: an exception in the hub's
/// <c>OnConnectedAsync</c> makes SignalR close the connection with no reconnect allowed.
/// </summary>
public sealed class ChaosHubJoins
{
  private readonly ConcurrentDictionary<int, ChaosCountdown> _failures = new();
  private readonly ConcurrentDictionary<int, int> _joins = new();
  private readonly ConcurrentDictionary<int, TaskCompletionSource> _failed = new();
  private readonly ConcurrentDictionary<int, ConcurrentQueue<ChaosHold>> _holds = new();
  private ChaosCountdown _refusals = new(0);

  /// <summary>The next <paramref name="times"/> joins of the game's group fail.</summary>
  public void Fail(int gameId, int times = 1) => _failures[gameId] = new ChaosCountdown(times);

  /// <summary>Holds the next join of the game's group (one-shot) until released.</summary>
  public ChaosHold Hold(int gameId)
  {
    var hold = new ChaosHold();
    _holds.GetOrAdd(gameId, _ => new()).Enqueue(hold);
    return hold;
  }

  /// <summary>The next <paramref name="times"/> connections to the hub (any game) are closed by the server for good.</summary>
  public void RefuseConnections(int times = 1) => _refusals = new ChaosCountdown(times);

  /// <summary>How many connections were refused by injection.</summary>
  public int Refusals => _refusals.Fired;

  /// <summary>Completes when a join of the game has failed by injection (within <see cref="ChaosHold.Patience"/>).</summary>
  public Task Failed(int gameId) => Signal(gameId).Task.WaitAsync(ChaosHold.Patience);

  /// <summary>How many joins of the game failed by injection.</summary>
  public int FailuresFor(int gameId) => _failures.TryGetValue(gameId, out var f) ? f.Fired : 0;

  /// <summary>How many times a connection joined the game's group (failed joins included).</summary>
  public int JoinsFor(int gameId) => _joins.GetValueOrDefault(gameId);

  public void Clear()
  {
    _failures.Clear();
    _joins.Clear();
    _failed.Clear();
    foreach (var hold in _holds.Values.SelectMany(q => q))
      hold.Release();
    _holds.Clear();
    _refusals = new ChaosCountdown(0);
  }

  private TaskCompletionSource Signal(int gameId) =>
    _failed.GetOrAdd(gameId, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));

  /// <summary>The hub filter each chaos host adds to <c>GameHub</c>.</summary>
  public IHubFilter Filter => new JoinFilter(this);

  private sealed class JoinFilter(ChaosHubJoins joins) : IHubFilter
  {
    public Task OnConnectedAsync(HubLifetimeContext context, Func<HubLifetimeContext, Task> next) =>
      joins._refusals.TryFire() ? throw new HubException("Injected: the hub refused the connection") : next(context);

    public async ValueTask<object?> InvokeMethodAsync(HubInvocationContext context, Func<HubInvocationContext, ValueTask<object?>> next)
    {
      if (context.HubMethodName == "JoinGame" && context.HubMethodArguments is [int gameId])
      {
        joins._joins.AddOrUpdate(gameId, 1, (_, n) => n + 1);
        if (joins._failures.TryGetValue(gameId, out var failing) && failing.TryFire())
        {
          joins.Signal(gameId).TrySetResult();
          throw new HubException($"Injected: game {gameId}'s group could not be joined");
        }

        if (joins._holds.TryGetValue(gameId, out var holds) && holds.TryDequeue(out var hold))
          await hold.WaitAsync(context.Context.ConnectionAborted);
      }

      return await next(context);
    }
  }
}
