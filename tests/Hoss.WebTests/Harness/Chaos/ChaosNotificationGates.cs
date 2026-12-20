using System.Collections.Concurrent;
using Hoss.Features;
using Hoss.Features.Bots;
using Hoss.Realtime;
using Polecat;
using Wolverine;
using Wolverine.Runtime.Handlers;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// Holds a game's next <see cref="GameChanged"/> on one handler chain <em>before</em> that handler loads the snapshot: the
/// push chain (<see cref="ChaosChain.Push"/>) and the bot-driver chain (<see cref="ChaosChain.BotDriver"/>) separately,
/// since Wolverine 7 gives each handler its own envelope. A held message therefore works on whatever the stream holds
/// when it is released (a later snapshot under an earlier message), and other messages show whether they overtake it.
/// Holds are one-shot, taken in arrival order. Also counts every message each chain started, per game.
/// </summary>
public sealed class ChaosNotificationGates
{
  private readonly ChaosGateTable _gates = new();

  public ChaosHold Hold(int gameId, ChaosChain chain) => chain == ChaosChain.BotTurn
    ? throw new ArgumentException("BotTurn is held by ChaosBotGates.", nameof(chain))
    : _gates.Hold(gameId, chain);

  /// <summary>How many <see cref="GameChanged"/> for the game the chain started handling (held ones included).</summary>
  public int StartedFor(int gameId, ChaosChain chain) => _gates.StartedFor(gameId, chain);

  public void Clear() => _gates.Clear();

  internal Task BeforeAsync(ChaosChain chain, int gameId, CancellationToken ct) => _gates.BeforeAsync(chain, gameId, ct);
}

/// <summary>
/// Holds a game's next <see cref="BotTurn"/> before <see cref="BotTurnHandler"/> loads the stream, or makes the next turns
/// throw a <see cref="ChaosDatabaseException"/> there (as a transient SQL error would), and counts the turns that started.
/// </summary>
public sealed class ChaosBotGates
{
  private readonly ChaosGateTable _gates = new();
  private readonly ConcurrentDictionary<int, ChaosCountdown> _failures = new();

  public ChaosHold Hold(int gameId) => _gates.Hold(gameId, ChaosChain.BotTurn);

  // Red-commit stub: behaves as the one-shot Hold until the standing hold is implemented.
  public ChaosHold HoldAll(int gameId) => Hold(gameId);

  public void Fail(int gameId, int times = 1) => _failures[gameId] = new ChaosCountdown(times);

  public int FailuresFor(int gameId) => _failures.TryGetValue(gameId, out var f) ? f.Fired : 0;

  /// <summary>How many bot turns for the game started (held and failed ones included).</summary>
  public int StartedFor(int gameId) => _gates.StartedFor(gameId, ChaosChain.BotTurn);

  public void Clear()
  {
    _gates.Clear();
    _failures.Clear();
  }

  private int _running;
  private volatile bool _dropping;

  /// <summary>Bot turns inside <c>BotTurnHandler</c>'s middleware, waiting at a gate or playing (#294).</summary>
  public int Running => Volatile.Read(ref _running);

  public void Enter() => Interlocked.Increment(ref _running);

  public void Exit() => Interlocked.Decrement(ref _running);

  /// <summary>
  /// While the fixture resets (#294): a bot turn that reaches its gate, or is let go from it, is dropped instead of
  /// played, so no turn of the previous experiment commits while <c>ResetAllData</c> is deleting the snapshots and then
  /// the events (a commit in between stores a snapshot built without its <c>GameCreated</c>, whose players are null).
  /// </summary>
  public bool Dropping
  {
    get => _dropping;
    set => _dropping = value;
  }

  /// <summary>Waits until no bot turn is inside the middleware any more.</summary>
  public async Task WaitUntilIdleAsync(TimeSpan patience)
  {
    var deadline = DateTime.UtcNow + patience;
    while (Running > 0)
    {
      if (DateTime.UtcNow > deadline)
        throw new TimeoutException($"{Running} bot turn(s) still running after {patience.TotalSeconds:0}s");
      await Task.Delay(5);
    }
  }

  internal async Task<bool> BeforeAsync(int gameId, CancellationToken ct)
  {
    await _gates.BeforeAsync(ChaosChain.BotTurn, gameId, ct);
    if (_dropping)
      return false;
    if (_failures.TryGetValue(gameId, out var failing) && failing.TryFire())
      throw new ChaosDatabaseException($"Injected: bot turn for game {gameId} failed");
    return true;
  }
}

internal sealed class ChaosGateTable
{
  private readonly ConcurrentDictionary<(int GameId, ChaosChain Chain), ConcurrentQueue<ChaosHold>> _holds = new();
  private readonly ConcurrentDictionary<(int GameId, ChaosChain Chain), int> _started = new();

  // Every hold handed out, reached or not: a reached hold has left its queue, and Clear must still let its step go, or the
  // step keeps its handler's slot (a BotTurn queue slot) for the rest of the host's life.
  private readonly ConcurrentQueue<ChaosHold> _issued = new();

  public ChaosHold Hold(int gameId, ChaosChain chain)
  {
    var hold = new ChaosHold();
    _issued.Enqueue(hold);
    _holds.GetOrAdd((gameId, chain), _ => new()).Enqueue(hold);
    return hold;
  }

  public int StartedFor(int gameId, ChaosChain chain) => _started.GetValueOrDefault((gameId, chain));

  public void Clear()
  {
    while (_issued.TryDequeue(out var hold))
      hold.Release();
    _holds.Clear();
    _started.Clear();
  }

  public Task BeforeAsync(ChaosChain chain, int gameId, CancellationToken ct)
  {
    _started.AddOrUpdate((gameId, chain), 1, (_, n) => n + 1);
    return _holds.TryGetValue((gameId, chain), out var holds) && holds.TryDequeue(out var hold)
      ? hold.WaitAsync(ct)
      : Task.CompletedTask;
  }
}

/// <summary>
/// The Wolverine middleware the chaos host adds to the push chain: the gate, then the load fault (if one is armed for
/// this game) on the very session the handler is about to load the snapshot with.
/// </summary>
public static class ChaosPushMiddleware
{
  public static async Task BeforeAsync(GameChanged message, IQuerySession session, ChaosNotificationGates gates, ChaosLoadFaults loads, CancellationToken cancellation)
  {
    await gates.BeforeAsync(ChaosChain.Push, message.GameId, cancellation);
    loads.Arm(ChaosChain.Push, message.GameId, session);
  }

  public static bool AppliesTo(HandlerChain chain) => chain.Handlers.Any(h => h.HandlerType == typeof(GameChangedHandler));
}

/// <summary>The same on the bot-driver chain (its own envelope of the same <see cref="GameChanged"/>).</summary>
public static class ChaosBotDriverMiddleware
{
  public static async Task BeforeAsync(GameChanged message, IQuerySession session, ChaosNotificationGates gates, ChaosLoadFaults loads, CancellationToken cancellation)
  {
    await gates.BeforeAsync(ChaosChain.BotDriver, message.GameId, cancellation);
    loads.Arm(ChaosChain.BotDriver, message.GameId, session);
  }

  public static bool AppliesTo(HandlerChain chain) => chain.Handlers.Any(h => h.HandlerType == typeof(BotDriverHandler));
}

/// <summary>The same on the <see cref="BotTurn"/> chain, plus <see cref="ChaosBotGates"/>' injected failure.</summary>
public sealed class ChaosBotTurnMiddleware
{
  // Wolverine constructs one middleware instance per message, so Before and Finally of the same turn share this flag.
  // Wolverine generates the Before call outside the try/finally that runs Finally, so a Before that throws
  // (ChaosBotGates' injected failure) never reaches Finally; Before exits such a turn, and a dropped one, itself (#294).
  private bool _playing;

  public async Task<HandlerContinuation> BeforeAsync(BotTurn turn, IDocumentSession session, ChaosBotGates bots, ChaosLoadFaults loads, CancellationToken cancellation)
  {
    bots.Enter();
    try
    {
      if (!await bots.BeforeAsync(turn.GameId, cancellation))   // dropped: the fixture is resetting (#294)
        return HandlerContinuation.Stop;
      loads.Arm(ChaosChain.BotTurn, turn.GameId, session);
      _playing = true;
      return HandlerContinuation.Continue;
    }
    finally
    {
      if (!_playing)
        bots.Exit();   // dropped, or threw before the turn was played
    }
  }

  /// <summary>Runs after the turn, committed or not, and when the handler threw.</summary>
  public void Finally(ChaosBotGates bots)
  {
    if (_playing)
    {
      _playing = false;
      bots.Exit();
    }
  }

  public static bool AppliesTo(HandlerChain chain) => chain.MessageType == typeof(BotTurn);
}
