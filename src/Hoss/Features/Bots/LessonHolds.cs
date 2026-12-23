using Hoss.Domain;
using Hoss.Features.Lessons;

namespace Hoss.Features.Bots;

/// <summary>
/// The lesson holds (LEARN TO PLAY, <see cref="LessonHold"/>): the games whose bots wait while the learner reads the
/// coach, kept in memory (one app copy, ADR 0006). Nothing is stored or logged: a restart forgets every hold, which at
/// worst lets the bots move a little early, so <see cref="BotRecovery"/>'s sweep at startup finds nothing held. A hold
/// ends at the release or after <see cref="LessonHold.Longest"/>, whichever comes first; holding again starts the minute
/// over (the lesson's next step).
/// </summary>
/// <remarks>
/// <see cref="BotDriverHandler"/> waits on <see cref="WaitAsync"/> after the bot's thinking time, so a turn that comes
/// due while the table is held is not lost: it is sent the moment the hold ends, and <see cref="BotTurnHandler"/>'s
/// version check still drops it if the table moved meanwhile.
/// </remarks>
public sealed class LessonHolds(TimeProvider clock)
{
  // Past this many games remembered, the ones whose hold is over are dropped (they hold nothing).
  private const int Prune = 1024;

  private readonly Lock _holding = new();
  private readonly Dictionary<int, Entry> _held = [];

  /// <summary>
  /// Whether <paramref name="playerId"/> may hold or release game <paramref name="game"/>'s bots: only a person seated
  /// there (not a bot, not someone who left), only with the seat's token (as <c>SeatGuard</c> checks it), and only when
  /// every other seat is a bot, so no other person is ever kept waiting. <see cref="LessonHoldOutcome.Held"/> means yes.
  /// </summary>
  public static LessonHoldOutcome Check(HossGame? game, PlayerId playerId, string? seatToken) =>
    game?.Player(playerId) is not { IsPerson: true } seat ? LessonHoldOutcome.NotSeated
    : !seat.Proves(seatToken) ? LessonHoldOutcome.SeatTokenRequired
    : game.Players.Any(p => p.Id != playerId && p.Bot is null) ? LessonHoldOutcome.NotAlone
    : LessonHoldOutcome.Held;

  /// <summary>Holds the game's bots for <see cref="LessonHold.Longest"/> from now (again: the minute starts over).</summary>
  public void Hold(int gameId)
  {
    var now = clock.GetUtcNow();
    lock (_holding)
    {
      if (_held.Count >= Prune)
        foreach (var over in _held.Where(h => h.Value.Until <= now).Select(h => h.Key).ToList())
          _held.Remove(over);
      if (!_held.TryGetValue(gameId, out var hold))
        _held[gameId] = hold = new Entry();
      hold.Until = now + LessonHold.Longest;
    }
  }

  /// <summary>Lets the game's bots go on; a game that was not held is left as it is.</summary>
  public void Release(int gameId)
  {
    Entry? hold;
    lock (_holding)
      _held.Remove(gameId, out hold);
    hold?.Released.TrySetResult();
  }

  /// <summary>Whether the game's bots wait now.</summary>
  public bool IsHeld(int gameId)
  {
    lock (_holding)
      return _held.TryGetValue(gameId, out var hold) && hold.Until > clock.GetUtcNow();
  }

  /// <summary>Returns once the game is not held: at once, or at the release, or when the hold runs out.</summary>
  public async Task WaitAsync(int gameId, CancellationToken ct)
  {
    while (true)
    {
      Entry? hold;
      TimeSpan left;
      lock (_holding)
      {
        if (!_held.TryGetValue(gameId, out hold))
          return;
        left = hold.Until - clock.GetUtcNow();
        if (left <= TimeSpan.Zero)
        {
          _held.Remove(gameId);
          hold.Released.TrySetResult();
          return;
        }
      }

      using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
      var runsOut = Task.Delay(left, clock, stop.Token);
      // ConfigureAwait(false): the wait never needs its caller's context to finish (#389, as #381).
      await Task.WhenAny(hold.Released.Task, runsOut).ConfigureAwait(false);
      // Cancel, not CancelAsync: CancelAsync runs on a thread-pool thread, so a turn let through by the hold running out
      // would wait for a free one (#439). The only callback is the delay's own, which just stops its timer.
#pragma warning disable CA1849 // the synchronous Cancel is the point here
      stop.Cancel();   // stops the timer when the release came first
#pragma warning restore CA1849
      ct.ThrowIfCancellationRequested();
    }
  }

  private sealed class Entry
  {
    public DateTimeOffset Until { get; set; }

    public TaskCompletionSource Released { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
  }
}
