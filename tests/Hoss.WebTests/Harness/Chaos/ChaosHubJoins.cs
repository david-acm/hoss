using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// Fails the hub's <c>JoinGame(gameId)</c> (#97): the next calls for a game throw <see cref="HubException"/> on the
/// server, as a group add that failed would, so the client's connection is up but not in the game's group. Shared by
/// every host the fixture starts; each host's hub runs <see cref="Filter"/>. Counts every join per game.
/// </summary>
public sealed class ChaosHubJoins
{
  private readonly ConcurrentDictionary<int, ChaosCountdown> _failures = new();
  private readonly ConcurrentDictionary<int, int> _joins = new();
  private readonly ConcurrentDictionary<int, TaskCompletionSource> _failed = new();

  /// <summary>The next <paramref name="times"/> joins of the game's group fail.</summary>
  public void Fail(int gameId, int times = 1) => _failures[gameId] = new ChaosCountdown(times);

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
  }

  private TaskCompletionSource Signal(int gameId) =>
    _failed.GetOrAdd(gameId, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));

  /// <summary>The hub filter each chaos host adds to <c>GameHub</c>.</summary>
  public IHubFilter Filter => new JoinFilter(this);

  private sealed class JoinFilter(ChaosHubJoins joins) : IHubFilter
  {
    public ValueTask<object?> InvokeMethodAsync(HubInvocationContext context, Func<HubInvocationContext, ValueTask<object?>> next)
    {
      if (context.HubMethodName == "JoinGame" && context.HubMethodArguments is [int gameId])
      {
        joins._joins.AddOrUpdate(gameId, 1, (_, n) => n + 1);
        if (joins._failures.TryGetValue(gameId, out var failing) && failing.TryFire())
        {
          joins.Signal(gameId).TrySetResult();
          throw new HubException($"Injected: game {gameId}'s group could not be joined");
        }
      }

      return next(context);
    }
  }
}
