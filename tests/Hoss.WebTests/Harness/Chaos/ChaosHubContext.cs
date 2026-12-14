using System.Collections.Concurrent;
using Hoss.Features.GetGame;
using Hoss.Realtime;
using Microsoft.AspNetCore.SignalR;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// The faults on the <c>GameChanged</c> push, keyed by game: hold the next push, send every push twice, or make the
/// next pushes throw. Shared by every host the chaos fixture starts (it outlives a restart); each host's
/// <see cref="ChaosHubContext"/> consults it. Also the record of what actually left for each game's group.
/// </summary>
public sealed class ChaosHubFaults
{
  private readonly ConcurrentDictionary<int, ConcurrentQueue<ChaosHold>> _holds = new();
  private readonly ConcurrentDictionary<int, bool> _duplicates = new();
  private readonly ConcurrentDictionary<int, ChaosCountdown> _failures = new();
  private readonly ConcurrentDictionary<int, ConcurrentQueue<long>> _sent = new();
  private TaskCompletionSource _attempted = NewSignal();

  /// <summary>Holds the next push for the game (one-shot, in arrival order) until released. Its view is already built.</summary>
  public ChaosHold Hold(int gameId)
  {
    var hold = new ChaosHold();
    _holds.GetOrAdd(gameId, _ => new()).Enqueue(hold);
    return hold;
  }

  /// <summary>Every push for the game goes out twice, back to back.</summary>
  public void Duplicate(int gameId) => _duplicates[gameId] = true;

  /// <summary>Pushes for the game go out once again.</summary>
  public void StopDuplicating(int gameId) => _duplicates.TryRemove(gameId, out _);

  /// <summary>The next <paramref name="times"/> pushes for the game throw <see cref="HubException"/>, as a failing send would.</summary>
  public void Fail(int gameId, int times = 1) => _failures[gameId] = new ChaosCountdown(times);

  /// <summary>How many pushes for the game failed by injection.</summary>
  public int FailuresFor(int gameId) => _failures.TryGetValue(gameId, out var f) ? f.Fired : 0;

  /// <summary>The versions of the views that actually left for the game's group, in send order.</summary>
  public IReadOnlyList<long> SentFor(int gameId) => _sent.TryGetValue(gameId, out var sent) ? [.. sent] : [];

  /// <summary>Completes the next time any push is attempted (sent, held, duplicated or failed).</summary>
  public Task NextAttemptAsync(CancellationToken ct) => Volatile.Read(ref _attempted).Task.WaitAsync(ct);

  public void Clear()
  {
    foreach (var hold in _holds.Values.SelectMany(q => q))
      hold.Release();
    _holds.Clear();
    _duplicates.Clear();
    _failures.Clear();
    _sent.Clear();
  }

  internal async Task SendAsync(HubLifetimeManager<GameHub> lifetime, string group, string method, object?[] args, CancellationToken ct)
  {
    var gameId = GameIdOf(group);
    try
    {
      if (gameId is { } id)
      {
        if (_holds.TryGetValue(id, out var holds) && holds.TryDequeue(out var hold))
          await hold.WaitAsync(ct);
        if (_failures.TryGetValue(id, out var failing) && failing.TryFire())
          throw new HubException($"Injected push failure for game {id}");
        if (_duplicates.ContainsKey(id))
          await DeliverAsync(lifetime, id, group, method, args, ct);
      }

      await DeliverAsync(lifetime, gameId, group, method, args, ct);
    }
    finally
    {
      Interlocked.Exchange(ref _attempted, NewSignal()).TrySetResult();
    }
  }

  private async Task DeliverAsync(HubLifetimeManager<GameHub> lifetime, int? gameId, string group, string method, object?[] args, CancellationToken ct)
  {
    await lifetime.SendGroupAsync(group, method, args, ct);
    if (gameId is { } id)
      _sent.GetOrAdd(id, _ => new()).Enqueue(args is [GameResponse view, ..] ? view.Version : -1);
  }

  private static int? GameIdOf(string group) =>
    group.StartsWith("game-", StringComparison.Ordinal) && int.TryParse(group.AsSpan(5), out var id) ? id : null;

  private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}

/// <summary>
/// The chaos host's <see cref="IHubContext{GameHub}"/>: the real SignalR hub (its <see cref="HubLifetimeManager{THub}"/>,
/// so connected clients really receive the push) with <see cref="ChaosHubFaults"/> in front of the group send. The view
/// has been built when it gets here (the handler loaded the snapshot), so a held push keeps the version it was loaded at:
/// a push that is slow on the wire. Only the group send <c>GameChangedHandler</c> uses is supported.
/// </summary>
public sealed class ChaosHubContext(HubLifetimeManager<GameHub> lifetime, ChaosHubFaults faults) : IHubContext<GameHub>
{
  public IHubClients Clients => new GroupClients(this);

  public IGroupManager Groups => new GroupManager(lifetime);

  private sealed class GroupClients(ChaosHubContext owner) : IHubClients
  {
    public IClientProxy Group(string groupName) => new GroupProxy(owner, groupName);

    public IClientProxy All => throw Unsupported();
    public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw Unsupported();
    public IClientProxy Client(string connectionId) => throw Unsupported();
    public IClientProxy Clients(IReadOnlyList<string> connectionIds) => throw Unsupported();
    public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => throw Unsupported();
    public IClientProxy Groups(IReadOnlyList<string> groupNames) => throw Unsupported();
    public IClientProxy User(string userId) => throw Unsupported();
    public IClientProxy Users(IReadOnlyList<string> userIds) => throw Unsupported();

    private static NotSupportedException Unsupported() => new("The chaos hub context supports only the group send GameChangedHandler uses.");
  }

  private sealed class GroupProxy(ChaosHubContext owner, string group) : IClientProxy
  {
    public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default) =>
      owner.SendAsync(group, method, args, cancellationToken);
  }

  private Task SendAsync(string group, string method, object?[] args, CancellationToken ct) => faults.SendAsync(lifetime, group, method, args, ct);

  private sealed class GroupManager(HubLifetimeManager<GameHub> lifetime) : IGroupManager
  {
    public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken ct = default) =>
      lifetime.AddToGroupAsync(connectionId, groupName, ct);

    public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken ct = default) =>
      lifetime.RemoveFromGroupAsync(connectionId, groupName, ct);
  }
}
