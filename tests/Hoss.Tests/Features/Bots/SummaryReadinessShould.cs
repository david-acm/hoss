using Hoss.Domain;
using Hoss.Features.Bots;
using Hoss.Features.SummaryReady;
using static Hoss.Domain.HossEvents;

namespace Hoss.Tests.Features.Bots;

/// <summary>
/// Ephemeral hand-summary readiness (issue #349): closing the hand summary signals the server for that
/// (game, hand, seat); once every waiting seated human has dismissed, a bot dealer wakes immediately and a
/// human dealer's NEXT HAND unlocks early.
/// </summary>
public class SummaryReadinessShould
{
  private const int GameCode = 4242;
  private const string AnnsToken = "anns-token";
  private const string BobsToken = "bobs-token";
  private const string CidsToken = "cids-token";
  private readonly TickingClock _clock = new();

  private static HossGame ScoredHand(object[] seats, int dealerSeat = 1)
  {
    var cards = Deck.All.ToArray();
    var hands = new Dictionary<Seat, IReadOnlyList<Card>>
    {
      [new Seat(0)] = cards[0..6],
      [new Seat(1)] = cards[6..12],
      [new Seat(2)] = cards[12..18],
      [new Seat(3)] = cards[18..24],
    };
    var dealtDealer = new Seat((dealerSeat + Seat.Count - 1) % Seat.Count);
    return Lobby.Given([
      .. seats,
      new V1.HandDealt(1, dealtDealer, hands),
      new V1.HandScored(Team.NorthSouth, 4, new GameScore(4, 0)),
    ]);
  }

  private static readonly object[] SoloAnnWithThreeBots =
  [
    Lobby.Created,
    Lobby.JoinedV2(1, "Ann", Team.NorthSouth, 0, SeatToken.Hash(AnnsToken)),
    new V1.BotSeated(new PlayerId(2), "Ada", Team.EastWest, new Seat(1), BotLevel.Easy),
    new V1.BotSeated(new PlayerId(3), "Bix", Team.NorthSouth, new Seat(2), BotLevel.Easy),
    new V1.BotSeated(new PlayerId(4), "Cleo", Team.EastWest, new Seat(3), BotLevel.Easy),
  ];

  private static readonly object[] TwoHumansTwoBots =
  [
    Lobby.Created,
    Lobby.JoinedV2(1, "Ann", Team.NorthSouth, 0, SeatToken.Hash(AnnsToken)),
    new V1.BotSeated(new PlayerId(2), "Ada", Team.EastWest, new Seat(1), BotLevel.Easy),
    Lobby.JoinedV2(3, "Cid", Team.NorthSouth, 2, SeatToken.Hash(CidsToken)),
    new V1.BotSeated(new PlayerId(4), "Cleo", Team.EastWest, new Seat(3), BotLevel.Easy),
  ];

  private static readonly object[] ThreeHumansOneBot =
  [
    Lobby.Created,
    Lobby.JoinedV2(1, "Ann", Team.NorthSouth, 0, SeatToken.Hash(AnnsToken)),
    Lobby.JoinedV2(2, "Bob", Team.EastWest, 1, SeatToken.Hash(BobsToken)),
    Lobby.JoinedV2(3, "Cid", Team.NorthSouth, 2, SeatToken.Hash(CidsToken)),
    new V1.BotSeated(new PlayerId(4), "Cleo", Team.EastWest, new Seat(3), BotLevel.Easy),
  ];

  [Fact]
  public void Trigger_all_ready_immediately_when_a_solo_human_dismisses_for_a_bot_dealer()
  {
    var readiness = new SummaryReadiness(_clock);
    var game = ScoredHand(SoloAnnWithThreeBots, dealerSeat: 1);

    readiness.RecordDismiss(game, new PlayerId(1), AnnsToken, 1).Should().Be(SummaryDismissOutcome.AllReady);
  }

  [Fact]
  public void Wait_until_every_seated_human_dismisses_when_a_bot_is_dealer()
  {
    var readiness = new SummaryReadiness(_clock);
    var game = ScoredHand(TwoHumansTwoBots, dealerSeat: 1);

    readiness.RecordDismiss(game, new PlayerId(1), AnnsToken, 1).Should().Be(SummaryDismissOutcome.Recorded);
    readiness.RecordDismiss(game, new PlayerId(3), CidsToken, 1).Should().Be(SummaryDismissOutcome.AllReady);
  }

  [Fact]
  public void Unlock_human_dealer_once_all_other_seated_humans_dismiss()
  {
    var readiness = new SummaryReadiness(_clock);
    // Ann (seat 0) is the human next dealer; Bob (seat 1) and Cid (seat 2) are non-dealer humans.
    var game = ScoredHand(ThreeHumansOneBot, dealerSeat: 0);

    readiness.RecordDismiss(game, new PlayerId(2), BobsToken, 1).Should().Be(SummaryDismissOutcome.Recorded);
    readiness.RecordDismiss(game, new PlayerId(3), CidsToken, 1).Should().Be(SummaryDismissOutcome.AllReady);
  }

  [Fact]
  public void Ignore_bots_and_players_who_left_when_checking_all_ready()
  {
    var readiness = new SummaryReadiness(_clock);
    var game = HossGame.Fold(ScoredHand(TwoHumansTwoBots, dealerSeat: 1), [new V1.PlayerLeft(new PlayerId(3), new Seat(2))]);

    // Cid left, so Ann is the only seated human remaining.
    readiness.RecordDismiss(game, new PlayerId(1), AnnsToken, 1).Should().Be(SummaryDismissOutcome.AllReady);
  }

  [Fact]
  public void Reject_unseated_players_missing_tokens_and_stale_hand_numbers()
  {
    var readiness = new SummaryReadiness(_clock);
    var game = ScoredHand(SoloAnnWithThreeBots, dealerSeat: 1);

    readiness.RecordDismiss(null, new PlayerId(1), AnnsToken, 1).Should().Be(SummaryDismissOutcome.NotSeated);
    readiness.RecordDismiss(game, new PlayerId(2), AnnsToken, 1).Should().Be(SummaryDismissOutcome.NotSeated, "seat 1 is a bot");
    readiness.RecordDismiss(game, new PlayerId(1), "wrong-token", 1).Should().Be(SummaryDismissOutcome.SeatTokenRequired);
    readiness.RecordDismiss(game, new PlayerId(1), null, 1).Should().Be(SummaryDismissOutcome.SeatTokenRequired);
    readiness.RecordDismiss(game, new PlayerId(1), AnnsToken, 99).Should().Be(SummaryDismissOutcome.StaleHand);
  }

  [Fact]
  public void Treat_duplicate_dismisses_from_the_same_seat_as_harmless()
  {
    var readiness = new SummaryReadiness(_clock);
    var game = ScoredHand(TwoHumansTwoBots, dealerSeat: 1);

    readiness.RecordDismiss(game, new PlayerId(1), AnnsToken, 1).Should().Be(SummaryDismissOutcome.Recorded);
    readiness.RecordDismiss(game, new PlayerId(1), AnnsToken, 1).Should().Be(SummaryDismissOutcome.Recorded);
    readiness.RecordDismiss(game, new PlayerId(3), CidsToken, 1).Should().Be(SummaryDismissOutcome.AllReady);
    readiness.RecordDismiss(game, new PlayerId(3), CidsToken, 1).Should().Be(SummaryDismissOutcome.AllReady);
  }

  [Fact]
  public async Task Wake_WaitForDealDelayAsync_immediately_when_all_ready_arrives()
  {
    var readiness = new SummaryReadiness(_clock);
    var game = ScoredHand(SoloAnnWithThreeBots, dealerSeat: 1);

    var waiting = readiness.WaitForDealDelayAsync(game.GameId.Value, 1, TimeSpan.FromSeconds(15), CancellationToken.None);
    waiting.IsCompleted.Should().BeFalse();

    readiness.RecordDismiss(game, new PlayerId(1), AnnsToken, 1).Should().Be(SummaryDismissOutcome.AllReady);

    await waiting.WaitAsync(TimeSpan.FromSeconds(2));
  }

  [Fact]
  public async Task Wake_the_waiting_dealer_even_while_the_callers_context_is_busy()
  {
    // #366/#367: xUnit runs async tests on a context with one thread per core; when other tests hold those threads,
    // a continuation posted back to it waits its turn and the 2 s wait below ran out. The handler's own wait must
    // not need its caller's context to finish (Wolverine and SignalR have none, a test runner does).
    var readiness = new SummaryReadiness(_clock);
    var game = ScoredHand(SoloAnnWithThreeBots, dealerSeat: 1);
    var busy = new BusyContext();
    var before = SynchronizationContext.Current;

    Task waiting;
    SynchronizationContext.SetSynchronizationContext(busy);
    try
    {
      waiting = readiness.WaitForDealDelayAsync(game.GameId.Value, 1, TimeSpan.FromSeconds(15), CancellationToken.None);
      readiness.RecordDismiss(game, new PlayerId(1), AnnsToken, 1).Should().Be(SummaryDismissOutcome.AllReady);
    }
    finally
    {
      SynchronizationContext.SetSynchronizationContext(before);
    }

    await waiting.WaitAsync(TimeSpan.FromSeconds(2));
    busy.Posted.Should().Be(0, "nothing waits for the caller's context");
  }

  [Fact]
  public async Task Wake_the_waiting_dealer_when_the_delay_runs_out_even_while_the_callers_context_is_busy()
  {
    var readiness = new SummaryReadiness(_clock);
    var game = ScoredHand(TwoHumansTwoBots, dealerSeat: 1);
    var busy = new BusyContext();
    var before = SynchronizationContext.Current;

    Task waiting;
    SynchronizationContext.SetSynchronizationContext(busy);
    try
    {
      waiting = readiness.WaitForDealDelayAsync(game.GameId.Value, 1, TimeSpan.FromSeconds(15), CancellationToken.None);
      _clock.Advance(TimeSpan.FromSeconds(15));
    }
    finally
    {
      SynchronizationContext.SetSynchronizationContext(before);
    }

    await waiting.WaitAsync(TimeSpan.FromSeconds(2));
    busy.Posted.Should().Be(0, "nothing waits for the caller's context");
  }

  /// <summary>A context whose threads are all taken: what is posted to it never runs.</summary>
  private sealed class BusyContext : SynchronizationContext
  {
    private int _posted;
    public int Posted => Volatile.Read(ref _posted);
    public override void Post(SendOrPostCallback d, object? state) => Interlocked.Increment(ref _posted);
    public override void Send(SendOrPostCallback d, object? state) => Interlocked.Increment(ref _posted);
  }

  [Fact]
  public async Task Return_immediately_from_WaitForDealDelayAsync_if_all_ready_arrived_first()
  {
    var readiness = new SummaryReadiness(_clock);
    var game = ScoredHand(SoloAnnWithThreeBots, dealerSeat: 1);

    readiness.RecordDismiss(game, new PlayerId(1), AnnsToken, 1).Should().Be(SummaryDismissOutcome.AllReady);

    await readiness.WaitForDealDelayAsync(game.GameId.Value, 1, TimeSpan.FromSeconds(15), CancellationToken.None)
      .WaitAsync(TimeSpan.FromSeconds(2));
  }

  [Fact]
  public async Task Wait_the_full_deal_delay_when_not_all_humans_dismiss()
  {
    var readiness = new SummaryReadiness(_clock);
    var game = ScoredHand(TwoHumansTwoBots, dealerSeat: 1);
    readiness.RecordDismiss(game, new PlayerId(1), AnnsToken, 1).Should().Be(SummaryDismissOutcome.Recorded);

    var waiting = readiness.WaitForDealDelayAsync(game.GameId.Value, 1, TimeSpan.FromSeconds(15), CancellationToken.None);
    _clock.Advance(TimeSpan.FromSeconds(14));
    await Task.Yield();
    waiting.IsCompleted.Should().BeFalse();

    _clock.Advance(TimeSpan.FromSeconds(1));
    await waiting.WaitAsync(TimeSpan.FromSeconds(2));
  }

  [Fact]
  public async Task Return_immediately_from_WaitForDealDelayAsync_when_delay_is_zero()
  {
    var readiness = new SummaryReadiness(_clock);

    await readiness.WaitForDealDelayAsync(GameCode, 1, TimeSpan.Zero, CancellationToken.None)
      .WaitAsync(TimeSpan.FromSeconds(2));
  }

  [Fact]
  public void Evict_expired_entries_that_never_became_all_ready_once_the_table_is_full()
  {
    var readiness = new SummaryReadiness(_clock);
    var game = ScoredHand(TwoHumansTwoBots, dealerSeat: 1);

    // 1,024 hands nobody finishes dismissing (players never tap CONTINUE, or leave): none becomes AllReady.
    for (var i = 0; i < 1024; i++)
    {
      _ = readiness.WaitForDealDelayAsync(100_000 + i, 1, TimeSpan.FromSeconds(15), CancellationToken.None);
    }
    readiness.TrackedGames.Should().Be(1024);

    _clock.Advance(SummaryReadiness.KeepFor + TimeSpan.FromSeconds(1));
    _ = readiness.WaitForDealDelayAsync(200_000, 1, TimeSpan.FromSeconds(15), CancellationToken.None);

    readiness.TrackedGames.Should().Be(1, "expired hands nobody finished dismissing are dropped, so abandoned games never pile up");
  }

  [Fact]
  public void Keep_a_partly_dismissed_hand_while_it_is_still_within_its_time()
  {
    var readiness = new SummaryReadiness(_clock);
    var game = ScoredHand(TwoHumansTwoBots, dealerSeat: 1);

    for (var i = 0; i < 1024; i++)
      _ = readiness.WaitForDealDelayAsync(100_000 + i, 1, TimeSpan.FromSeconds(15), CancellationToken.None);
    readiness.RecordDismiss(game, new PlayerId(1), AnnsToken, 1).Should().Be(SummaryDismissOutcome.Recorded);

    _clock.Advance(TimeSpan.FromSeconds(20));
    _ = readiness.WaitForDealDelayAsync(200_000, 1, TimeSpan.FromSeconds(15), CancellationToken.None);

    readiness.RecordDismiss(game, new PlayerId(3), CidsToken, 1).Should().Be(SummaryDismissOutcome.AllReady,
      "Ann's dismiss is still remembered while the hand is recent");
  }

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
      foreach (var timer in due)
        timer.Fire();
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
