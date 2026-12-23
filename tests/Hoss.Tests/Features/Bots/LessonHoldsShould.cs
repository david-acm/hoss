using Hoss.Domain;
using Hoss.Features.Bots;
using Hoss.Features.Lessons;
using static Hoss.Domain.HossEvents;

namespace Hoss.Tests.Features.Bots;

/// <summary>
/// The lesson hold (LEARN TO PLAY): who may hold a table (the one person at a table of bots, with the seat's token), and
/// how a hold keeps a waiting bot turn until the release or <see cref="LessonHold.Longest"/>.
/// </summary>
public class LessonHoldsShould
{
  private const string AnnsToken = "anns-token";
  private const int GameCode = 4242;
  private readonly TickingClock _clock = new();

  private static readonly object[] AnnWithThreeBots =
  [
    Lobby.Created,
    Lobby.JoinedV2(1, "Ann", Team.NorthSouth, 0, SeatToken.Hash(AnnsToken)),
    new V1.BotSeated(new PlayerId(2), "Ada", Team.EastWest, new Seat(1), BotLevel.Easy),
    new V1.BotSeated(new PlayerId(3), "Bix", Team.NorthSouth, new Seat(2), BotLevel.Easy),
    new V1.BotSeated(new PlayerId(4), "Cleo", Team.EastWest, new Seat(3), BotLevel.Easy),
  ];

  [Fact]
  public void Let_the_one_person_at_a_table_of_bots_hold_it_with_the_seats_token() =>
    LessonHolds.Check(Lobby.Given(AnnWithThreeBots), new PlayerId(1), AnnsToken).Should().Be(LessonHoldOutcome.Held);

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("someone-elses")]
  public void Refuse_a_hold_without_the_seats_token(string? token) =>
    LessonHolds.Check(Lobby.Given(AnnWithThreeBots), new PlayerId(1), token).Should().Be(LessonHoldOutcome.SeatTokenRequired);

  [Fact]
  public void Refuse_a_hold_for_a_bot_a_stranger_or_a_game_that_does_not_exist()
  {
    var game = Lobby.Given(AnnWithThreeBots);

    LessonHolds.Check(game, new PlayerId(2), AnnsToken).Should().Be(LessonHoldOutcome.NotSeated, "seat 1 is a bot");
    LessonHolds.Check(game, new PlayerId(9), AnnsToken).Should().Be(LessonHoldOutcome.NotSeated);
    LessonHolds.Check(null, new PlayerId(1), AnnsToken).Should().Be(LessonHoldOutcome.NotSeated);
  }

  [Fact]
  public void Refuse_a_hold_when_another_person_sits_at_the_table()
  {
    var game = Lobby.Given(
      Lobby.Created,
      Lobby.JoinedV2(1, "Ann", Team.NorthSouth, 0, SeatToken.Hash(AnnsToken)),
      Lobby.JoinedV2(2, "Bob", Team.EastWest, 1, SeatToken.Hash("bobs-token")));

    LessonHolds.Check(game, new PlayerId(1), AnnsToken).Should().Be(LessonHoldOutcome.NotAlone);
  }

  [Fact]
  public void Count_a_person_who_left_and_may_come_back_as_someone_at_the_table()
  {
    var game = Lobby.Given(
      Lobby.Created,
      Lobby.JoinedV2(1, "Ann", Team.NorthSouth, 0, SeatToken.Hash(AnnsToken)),
      Lobby.JoinedV2(2, "Bob", Team.EastWest, 1, SeatToken.Hash("bobs-token")),
      new V1.PlayerLeft(new PlayerId(2), new Seat(1)));

    LessonHolds.Check(game, new PlayerId(1), AnnsToken).Should().Be(LessonHoldOutcome.NotAlone, "Bob's seat waits for him");

    var replaced = HossGame.Fold(game, [new V1.BotTookSeat(new Seat(1), "Ada", BotLevel.Easy, new PlayerId(1))]);
    LessonHolds.Check(replaced, new PlayerId(1), AnnsToken).Should().Be(LessonHoldOutcome.Held, "a bot plays Bob's seat now");
  }

  [Fact]
  public async Task Let_a_turn_through_at_once_when_nothing_is_held()
  {
    var holds = new LessonHolds(_clock);

    holds.IsHeld(GameCode).Should().BeFalse();
    await holds.WaitAsync(GameCode, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
  }

  [Fact]
  public async Task Keep_a_turn_waiting_until_the_release()
  {
    var holds = new LessonHolds(_clock);
    holds.Hold(GameCode);

    var waiting = holds.WaitAsync(GameCode, CancellationToken.None);
    waiting.IsCompleted.Should().BeFalse();
    holds.IsHeld(GameCode).Should().BeTrue();
    holds.IsHeld(GameCode + 1).Should().BeFalse("each game is held on its own");

    holds.Release(GameCode);

    await waiting.WaitAsync(TimeSpan.FromSeconds(5));
    holds.IsHeld(GameCode).Should().BeFalse();
    _clock.Waiting.Should().BeFalse("the timer of the longest wait was stopped with the release");
  }

  [Fact]
  public async Task Let_a_turn_through_at_the_release_even_while_the_callers_context_is_busy()
  {
    // #389: xUnit runs async tests on a context with one thread per core; when other tests hold those threads, a
    // continuation posted back to it waits its turn and the 5 s wait above ran out. The bot driver's wait must not need
    // its caller's context to finish (Wolverine has none, a test runner does), as for SummaryReadiness in #381.
    var holds = new LessonHolds(_clock);
    holds.Hold(GameCode);
    var busy = new BusyContext();

    var waiting = UnderContext(busy, () => holds.WaitAsync(GameCode, CancellationToken.None));
    holds.Release(GameCode);

    await waiting.WaitAsync(TimeSpan.FromSeconds(2));
    busy.Posted.Should().Be(0, "nothing waits for the caller's context");
  }

  [Fact]
  public async Task Let_a_turn_through_when_the_hold_runs_out_even_while_the_callers_context_is_busy()
  {
    var holds = new LessonHolds(_clock);
    holds.Hold(GameCode);
    var busy = new BusyContext();

    var waiting = UnderContext(busy, () => holds.WaitAsync(GameCode, CancellationToken.None));
    _clock.Advance(LessonHold.Longest);

    await waiting.WaitAsync(TimeSpan.FromSeconds(2));
    busy.Posted.Should().Be(0, "nothing waits for the caller's context");
  }

  [Fact]
  public void Let_a_turn_through_as_the_hold_runs_out_without_waiting_for_another_thread()
  {
    // #439: once the hold ran out, the wait still finished on another thread-pool thread (CancellationTokenSource.CancelAsync),
    // so on a busy CI runner the 2 s wait above ran out first. Now the timer's own thread lets the turn through.
    var holds = new LessonHolds(_clock);
    holds.Hold(GameCode);
    var waiting = holds.WaitAsync(GameCode, CancellationToken.None);

    _clock.Advance(LessonHold.Longest);

    waiting.IsCompletedSuccessfully.Should().BeTrue("nothing is left to wait for once the hold ran out");
  }

  [Fact]
  public async Task Let_a_turn_through_once_the_longest_hold_is_over()
  {
    var holds = new LessonHolds(_clock);
    holds.Hold(GameCode);
    var waiting = holds.WaitAsync(GameCode, CancellationToken.None);

    _clock.Advance(LessonHold.Longest - TimeSpan.FromSeconds(1));
    waiting.IsCompleted.Should().BeFalse();
    _clock.Advance(TimeSpan.FromSeconds(1));

    await waiting.WaitAsync(TimeSpan.FromSeconds(5));
    holds.IsHeld(GameCode).Should().BeFalse();
  }

  [Fact]
  public async Task Start_the_minute_over_when_the_learner_holds_again()
  {
    var holds = new LessonHolds(_clock);
    holds.Hold(GameCode);
    var waiting = holds.WaitAsync(GameCode, CancellationToken.None);

    _clock.Advance(TimeSpan.FromSeconds(50));
    holds.Hold(GameCode);   // the next step of the lesson
    _clock.Advance(TimeSpan.FromSeconds(10));
    while (!_clock.Waiting)   // the first minute's timer fired: the turn looks again and waits for the second
      await Task.Yield();
    waiting.IsCompleted.Should().BeFalse("the second hold has 50 s to go");

    _clock.Advance(TimeSpan.FromSeconds(50));
    await waiting.WaitAsync(TimeSpan.FromSeconds(5));
  }

  [Fact]
  public async Task Stop_waiting_when_the_host_stops()
  {
    var holds = new LessonHolds(_clock);
    holds.Hold(GameCode);
    using var stopping = new CancellationTokenSource();
    var waiting = holds.WaitAsync(GameCode, stopping.Token);

    await stopping.CancelAsync();

    await FluentActions.Awaiting(() => waiting.WaitAsync(TimeSpan.FromSeconds(5))).Should().ThrowAsync<OperationCanceledException>();
  }

  [Fact]
  public void Forget_holds_that_ran_out_once_many_games_were_held()
  {
    var holds = new LessonHolds(_clock);
    foreach (var game in Enumerable.Range(1, 1024))
      holds.Hold(game);
    _clock.Advance(LessonHold.Longest);

    holds.Hold(GameCode);

    holds.IsHeld(GameCode).Should().BeTrue();
    holds.IsHeld(1).Should().BeFalse("its minute is over");
  }

  [Fact]
  public void Release_a_table_that_was_never_held_without_complaint()
  {
    var holds = new LessonHolds(_clock);

    holds.Release(GameCode);

    holds.IsHeld(GameCode).Should().BeFalse();
  }

  private static Task UnderContext(SynchronizationContext context, Func<Task> start)
  {
    var before = SynchronizationContext.Current;
    SynchronizationContext.SetSynchronizationContext(context);
    try
    {
      return start();
    }
    finally
    {
      SynchronizationContext.SetSynchronizationContext(before);
    }
  }

  /// <summary>A context whose threads are all taken: what is posted to it never runs.</summary>
  private sealed class BusyContext : SynchronizationContext
  {
    private int _posted;
    public int Posted => Volatile.Read(ref _posted);
    public override void Post(SendOrPostCallback d, object? state) => Interlocked.Increment(ref _posted);
    public override void Send(SendOrPostCallback d, object? state) => Interlocked.Increment(ref _posted);
  }

  /// <summary>A clock that moves only when the test says so; its timers (<c>Task.Delay(…, clock)</c>) fire as it passes them.</summary>
  private sealed class TickingClock : TimeProvider
  {
    private readonly List<Timer> _timers = [];
    private DateTimeOffset _now = new(2026, 12, 16, 20, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public bool Waiting
    {
      get
      {
        lock (_timers)
          return _timers.Any(t => t.Due is not null);
      }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
      var timer = new Timer(this, callback, state);
      timer.Change(dueTime, period);
      return timer;
    }

    public void Advance(TimeSpan by)
    {
      _now += by;
      List<Timer> due;
      lock (_timers)
        due = [.. _timers.Where(t => t.Due is { } at && at <= _now)];
      // A real timer fires on a thread-pool thread with no synchronization context, not on the test's (xUnit's) one.
      var before = SynchronizationContext.Current;
      SynchronizationContext.SetSynchronizationContext(null);
      try
      {
        foreach (var timer in due)
          timer.Fire();
      }
      finally
      {
        SynchronizationContext.SetSynchronizationContext(before);
      }
    }

    private sealed class Timer(TickingClock clock, TimerCallback callback, object? state) : ITimer
    {
      public DateTimeOffset? Due { get; private set; }

      public bool Change(TimeSpan dueTime, TimeSpan period)
      {
        lock (clock._timers)
        {
          Due = dueTime == Timeout.InfiniteTimeSpan ? null : clock._now + dueTime;
          if (!clock._timers.Contains(this))
            clock._timers.Add(this);
        }
        return true;
      }

      public void Fire()
      {
        Due = null;
        callback(state);
      }

      public void Dispose()
      {
        lock (clock._timers)
          clock._timers.Remove(this);
      }

      public ValueTask DisposeAsync()
      {
        Dispose();
        return ValueTask.CompletedTask;
      }
    }
  }
}
