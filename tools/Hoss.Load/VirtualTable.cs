using Hoss.Domain;

namespace Hoss.Load;

/// <summary>How a virtual table ended.</summary>
public enum TableOutcome
{
  /// <summary>The game was won.</summary>
  Finished,

  /// <summary>The run ended (its time was up, or a ramp broke) with the game still going.</summary>
  Stopped,

  /// <summary>The table could not be set up (create, join or play-with-bots failed).</summary>
  SetupFailed,

  /// <summary>Nothing changed for <see cref="VirtualTable.StallAfter"/>: a lost push, a bot that never moved, a dead app.</summary>
  Stalled,

  /// <summary>A person's move kept failing (<see cref="VirtualTable.MaxFailedMoves"/> in a row).</summary>
  Stuck,
}

/// <summary>
/// One table of the load (docs/load-testing.md#the-virtual-table): four people (PLAY WITH FRIENDS, three joins, everyone
/// ready) or one person and three Medium bots (PLAY WITH BOTS), playing the game out with the real client. Every person
/// holds a hub connection and re-reads on each push (<see cref="VirtualPlayer"/>); the table loop finds whose move it is
/// from each person's own view, waits their think time (1-3 s, times <see cref="LoadOptions.Think"/>) and sends it.
/// </summary>
public sealed class VirtualTable(
  bool botTable,
  LoadOptions options,
  Func<string> nextName,
  Action<int> gameCreated,
  Measurements measurements,
  TimeProvider clock,
  Func<string, Func<Task<bool>>, Task<bool>> step)
{
  /// <summary>No change at the table for this long and nobody to move: the table is stalled (a bot dealer waits 15 s).</summary>
  public static readonly TimeSpan StallAfter = TimeSpan.FromSeconds(90);

  /// <summary>A person's moves failing this many times in a row: the table is stuck.</summary>
  public const int MaxFailedMoves = 5;

  /// <summary>The hand summary's cool-down: a human dealer's NEXT HAND waits for it (HandSummaryModal.CoolDown).</summary>
  public static readonly TimeSpan SummaryCoolDown = TimeSpan.FromSeconds(5);

  private readonly SemaphoreSlim _changed = new(0);
  private readonly List<VirtualPlayer> _players = [];
  private readonly Random _random = new();

  public int? GameId { get; private set; }

  public async Task<TableOutcome> RunAsync(CancellationToken ct)
  {
    try
    {
      if (!await SetUpAsync(ct))
        return ct.IsCancellationRequested ? TableOutcome.Stopped : TableOutcome.SetupFailed;
      return await PlayAsync(ct);
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested)
    {
      return TableOutcome.Stopped;
    }
    finally
    {
      foreach (var player in _players)
        await player.DisposeAsync();
    }
  }

  private VirtualPlayer Seat(BotMoveTracker? bots = null)
  {
    var player = new VirtualPlayer(nextName(), options.Target, measurements, clock, () => _changed.Release(), bots, options.ApplyPushes);
    _players.Add(player);
    return player;
  }

  private async Task<bool> SetUpAsync(CancellationToken ct)
  {
    var host = Seat(botTable ? new BotMoveTracker() : null);
    var opened = botTable
      ? await step("play-with-bots", async () => await host.Session.PlayWithBotsAsync(BotLevel.Medium, ct) is not null)
      : await step("create-and-join", async () => await host.Session.PlayWithFriendsAsync(ct) is not null);
    if (!opened || host.Session.GameId is not { } gameId)
      return false;

    GameId = gameId;
    gameCreated(gameId);
    if (!botTable)
    {
      foreach (var team in new[] { Team.NorthSouth, Team.EastWest, Team.EastWest })
      {
        var guest = Seat();
        await guest.Session.LoadAsync(gameId, playerId: null, ct: ct);
        if (!await step("join", async () => await guest.Session.JoinAsync(team, ct) is not null))
          return false;
      }
    }

    foreach (var player in _players)
      await player.ConnectAsync(gameId, ct);
    return true;
  }

  private async Task<TableOutcome> PlayAsync(CancellationToken ct)
  {
    var lastChange = clock.GetTimestamp();
    var failures = 0;
    while (true)
    {
      ct.ThrowIfCancellationRequested();
      if (_players.Any(p => p.Session.Game?.Stage == GameStage.Finished))
        return TableOutcome.Finished;

      foreach (var player in _players)
        if (player.Session.Game is { } seen && player.PlayerId is { } id && MovePicker.SummaryToDismiss(seen, id, player.Dismissed) is { } hand)
        {
          player.Dismissed = hand;
          _ = DismissLaterAsync(player, hand, ct);
        }

      if (NextMove() is var (mover, move))
      {
        await Task.Delay(ThinkFor(move, mover.Session.Game!), clock, ct);
        // The table may have moved on while this person thought: send what their view says now.
        if (mover.Session.Game is not { } now || MovePicker.Pick(now, mover.PlayerId!.Value, _random) is not { } current)
          continue;
        var ok = await step(current.Step, () => mover.PlayAsync(current, ct));
        failures = ok ? 0 : failures + 1;
        if (failures >= MaxFailedMoves)
          return TableOutcome.Stuck;
        lastChange = clock.GetTimestamp();
        continue;
      }

      if (await _changed.WaitAsync(TimeSpan.FromSeconds(1), ct))
      {
        lastChange = clock.GetTimestamp();
        while (_changed.CurrentCount > 0)
          await _changed.WaitAsync(ct);
      }
      else if (clock.GetElapsedTime(lastChange) > StallAfter)
      {
        measurements.Record(Measurements.Step + "table-stalled", clock.GetElapsedTime(lastChange), "stalled", failed: true);
        return TableOutcome.Stalled;
      }
    }
  }

  private (VirtualPlayer Player, Move Move)? NextMove()
  {
    foreach (var player in _players)
      if (player.Session.Game is { } view && player.PlayerId is { } id && MovePicker.Pick(view, id, _random) is { } move)
        return (player, move);
    return null;
  }

  private TimeSpan ThinkFor(Move move, Hoss.Features.GetGame.GameResponse view)
  {
    var think = TimeSpan.FromSeconds((1 + 2 * _random.NextDouble()) * options.Think);
    return move is Deal && view.HandNumber > 0 && think < SummaryCoolDown ? SummaryCoolDown : think;
  }

  private async Task DismissLaterAsync(VirtualPlayer player, int hand, CancellationToken ct)
  {
    try
    {
      await Task.Delay(TimeSpan.FromSeconds((1 + 2 * _random.NextDouble()) * options.Think), clock, ct);
      await player.DismissAsync(hand, ct);
    }
    catch (OperationCanceledException)
    {
      // the run ended first
    }
  }
}
