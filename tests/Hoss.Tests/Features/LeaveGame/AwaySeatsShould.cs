using Hoss.Domain;
using Hoss.Features.LeaveGame;
using Hoss.Tests.Telemetry;
using Microsoft.Extensions.Configuration;

namespace Hoss.Tests.Features.LeaveGame;

/// <summary>
/// Who is away and for how long (docs/away.md): the count starts when a seat's last page leaves the screen or closes, ends when any
/// of them is back, and leaves the game once when it runs out. What leaving does to the game is the decider's.
/// </summary>
public class AwaySeatsShould
{
  private const int Game = 4242;
  private const string Phone = "phone", Laptop = "laptop";
  private static readonly PlayerId Ann = new(1), Bob = new(2);
  private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10), Almost = TimeSpan.FromSeconds(9.9), TheRest = TimeSpan.FromSeconds(0.1);

  private readonly SteppedClock _clock = new();
  private readonly List<(int Game, PlayerId Player)> _left = [];
  private readonly List<(int Game, PlayerId Player)> _back = [];
  private readonly IConfigurationRoot _configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
  private readonly CancellationTokenSource _stopping = new();
  private AwayEnd _end = AwayEnd.Over;
  private Action _meanwhile = () => { };
  private readonly AwaySeats _seats;

  public AwaySeatsShould() =>
    _seats = new AwaySeats(new AwayTime(_configuration, new RecordingLogger<AwayTime>()), _clock, (game, player, _) =>
    {
      _left.Add((game, player));
      _meanwhile();
      return Task.FromResult(_end);
    }, (game, player, _) =>
    {
      _back.Add((game, player));
      return Task.CompletedTask;
    }, _stopping.Token);

  [Fact]
  public void Leave_once_for_a_player_whose_page_stays_off_the_screen()
  {
    _seats.Show(Phone, Game, Ann, shown: true);
    _clock.Advance(TimeSpan.FromHours(1));
    _left.Should().BeEmpty("the page is on screen");

    _seats.Show(Phone, Game, Ann, shown: false);
    _clock.Advance(Almost);
    _left.Should().BeEmpty();

    _clock.Advance(TheRest);
    _left.Should().Equal((Game, Ann));

    _clock.Advance(TimeSpan.FromHours(1));
    _left.Should().ContainSingle("they have left");
  }

  [Fact]
  public void Leave_for_a_player_who_closed_the_page()
  {
    _seats.Show(Phone, Game, Ann, shown: true);
    _seats.Closed(Phone);

    _clock.Advance(Limit);

    _left.Should().Equal((Game, Ann));
  }

  [Fact]
  public void Count_from_the_moment_the_page_was_minimized_when_its_connection_ends_later()
  {
    _seats.Show(Phone, Game, Ann, shown: true);
    _seats.Show(Phone, Game, Ann, shown: false);
    _clock.Advance(TimeSpan.FromSeconds(6));
    _seats.Closed(Phone);   // the phone stopped the app

    _clock.Advance(TimeSpan.FromSeconds(4));

    _left.Should().ContainSingle();
  }

  [Fact]
  public void Do_nothing_for_a_page_back_in_time_and_count_from_the_start_the_next_time()
  {
    _seats.Show(Phone, Game, Ann, shown: true);
    _seats.Show(Phone, Game, Ann, shown: false);
    _clock.Advance(Almost);
    _seats.Show(Phone, Game, Ann, shown: true);
    _clock.Advance(Limit);
    _left.Should().BeEmpty();

    _seats.Show(Phone, Game, Ann, shown: false);
    _clock.Advance(Almost);
    _left.Should().BeEmpty("the first absence is over");
    _clock.Advance(TheRest);
    _left.Should().ContainSingle();
  }

  [Fact]
  public void Do_nothing_for_a_page_reloaded_or_reconnected_in_time()
  {
    _seats.Show(Phone, Game, Ann, shown: true);
    _seats.Closed(Phone);
    _clock.Advance(TimeSpan.FromSeconds(3));
    _seats.Show("phone again", Game, Ann, shown: true);

    _clock.Advance(TimeSpan.FromMinutes(5));

    _left.Should().BeEmpty();
  }

  [Fact]
  public void Not_take_the_old_connections_end_for_the_player_leaving()
  {
    _seats.Show(Phone, Game, Ann, shown: true);
    _seats.Show("phone again", Game, Ann, shown: true);   // back on another network, before the server missed the first
    _seats.Closed(Phone);

    _clock.Advance(Limit);

    _left.Should().BeEmpty();
  }

  [Fact]
  public void Keep_the_seat_while_any_of_the_players_pages_is_on_screen()
  {
    _seats.Show(Phone, Game, Ann, shown: true);
    _seats.Show(Laptop, Game, Ann, shown: true);
    _seats.Show(Phone, Game, Ann, shown: false);
    _clock.Advance(Limit);
    _left.Should().BeEmpty("the laptop shows the table");

    _seats.Closed(Laptop);
    _clock.Advance(Limit);
    _left.Should().Equal((Game, Ann));
  }

  [Fact]
  public void Count_each_seat_by_itself()
  {
    _seats.Show(Phone, Game, Ann, shown: true);
    _seats.Show(Laptop, Game, Bob, shown: false);

    _clock.Advance(Limit);

    _left.Should().Equal((Game, Bob));
  }

  [Fact]
  public void Count_again_for_a_player_who_came_back_and_went_away_again()
  {
    _seats.Show(Phone, Game, Ann, shown: false);
    _clock.Advance(Limit);
    _seats.Show(Phone, Game, Ann, shown: true);
    _seats.Show(Phone, Game, Ann, shown: false);

    _clock.Advance(Limit);

    _left.Should().HaveCount(2);
  }

  [Fact]
  public void Give_the_seat_back_once_its_player_is_back_on_the_same_page()
  {
    _end = AwayEnd.Left;
    _seats.Show(Phone, Game, Ann, shown: false);
    _clock.Advance(Limit);
    _back.Should().BeEmpty("still away");

    _seats.Show(Phone, Game, Ann, shown: true);
    _seats.Show(Phone, Game, Ann, shown: true);

    _back.Should().Equal((Game, Ann));
  }

  [Fact]
  public void Give_the_seat_back_to_a_player_who_opens_the_game_again_long_after_closing_it()
  {
    _end = AwayEnd.Left;
    _seats.Show(Phone, Game, Ann, shown: true);
    _seats.Closed(Phone);
    _clock.Advance(TimeSpan.FromHours(5));

    _seats.Show(Laptop, Game, Bob, shown: true);
    _back.Should().BeEmpty("Bob never left");
    _seats.Show(Laptop, Game, Ann, shown: false);
    _back.Should().BeEmpty("opened in a tab behind another");
    _seats.Show(Laptop, Game, Ann, shown: true);

    _back.Should().Equal((Game, Ann));
  }

  [Fact]
  public void Leave_the_way_back_to_a_player_who_tapped_Leave_game()
  {
    _end = AwayEnd.Over;   // left already, by the button
    _seats.Show(Phone, Game, Ann, shown: false);
    _clock.Advance(Limit);

    _seats.Show(Phone, Game, Ann, shown: true);

    _back.Should().BeEmpty("they meant it: COME BACK TO YOUR SEAT is theirs to tap");
  }

  [Fact]
  public void Give_the_seat_back_to_a_player_who_returns_while_the_leaving_is_being_stored()
  {
    _end = AwayEnd.Left;
    _meanwhile = () => _seats.Show(Phone, Game, Ann, shown: true);
    _seats.Show(Phone, Game, Ann, shown: false);

    _clock.Advance(Limit);

    _left.Should().Equal((Game, Ann));
    _back.Should().Equal((Game, Ann));
  }

  [Fact]
  public void Give_a_player_who_went_away_in_the_lobby_the_whole_time_again_once_the_game_starts()
  {
    _end = AwayEnd.InTheLobby;
    _seats.Show(Phone, Game, Ann, shown: true);
    _seats.Closed(Phone);
    _clock.Advance(TimeSpan.FromMinutes(3));
    _left.Should().ContainSingle("asked once; the lobby keeps the seat");

    _seats.Moved(GameId.StreamKeyFor(Game + 1));
    _clock.Advance(Limit);
    _left.Should().ContainSingle("that was another game");

    _end = AwayEnd.Over;
    _seats.Moved(GameId.StreamKeyFor(Game));
    _clock.Advance(Almost);
    _left.Should().ContainSingle();
    _clock.Advance(TheRest);
    _left.Should().HaveCount(2);
  }

  [Fact]
  public void Not_miss_a_game_that_starts_just_as_the_time_runs_out_in_its_lobby()
  {
    _end = AwayEnd.InTheLobby;
    _meanwhile = () => _seats.Moved(GameId.StreamKeyFor(Game));   // the last player got ready while the seat was looked up
    _seats.Show(Phone, Game, Ann, shown: false);
    _clock.Advance(Limit);
    _left.Should().ContainSingle();

    (_end, _meanwhile) = (AwayEnd.Over, () => { });
    _clock.Advance(Limit);

    _left.Should().HaveCount(2);
  }

  [Fact]
  public void Not_count_a_player_back_in_the_lobby_before_the_game_starts()
  {
    _end = AwayEnd.InTheLobby;
    _seats.Show(Phone, Game, Ann, shown: false);
    _clock.Advance(Limit);
    _seats.Show(Phone, Game, Ann, shown: true);
    _left.Clear();

    _seats.Moved(GameId.StreamKeyFor(Game));
    _clock.Advance(Limit);

    _left.Should().BeEmpty();
  }

  [Fact]
  public void Follow_a_page_that_moves_to_another_game()
  {
    _seats.Show(Phone, Game, Ann, shown: true);
    _seats.Show(Phone, Game + 1, Ann, shown: true);   // the rematch

    _clock.Advance(Limit);

    _left.Should().Equal((Game, Ann));
    _seats.Knows(Phone, Game + 1, Ann).Should().BeTrue();
    _seats.Knows(Phone, Game, Ann).Should().BeFalse("its token is checked again for another seat");
  }

  [Fact]
  public void Count_nobody_when_it_is_switched_off()
  {
    _configuration[AwayTime.Key] = "0";
    _seats.Show(Phone, Game, Ann, shown: false);
    _seats.Closed(Phone);

    _clock.Advance(TimeSpan.FromHours(1));

    _left.Should().BeEmpty();
  }

  [Fact]
  public async Task Take_nobody_for_away_because_the_host_stops()
  {
    await _seats.Show(Phone, Game, Ann, shown: true);
    await _seats.Show(Laptop, Game, Bob, shown: false);

    await _stopping.CancelAsync();
    _seats.Closed(Phone);   // the stopping host closes every connection
    _clock.Advance(Limit);

    _left.Should().BeEmpty("the pages say how they are to the next host");
  }

  [Fact]
  public void Forget_seats_that_went_away_in_a_lobby_long_ago_once_there_are_many()
  {
    _end = AwayEnd.InTheLobby;
    for (var lobby = 1; lobby <= 1024; lobby++)
    {
      _seats.Show(Phone, lobby, Ann, shown: false);
      _seats.Closed(Phone);
    }
    _clock.Advance(TimeSpan.FromHours(1));
    _left.Clear();
    _seats.Show(Laptop, Game, Bob, shown: true);   // one more: the old ones make room

    _seats.Moved(GameId.StreamKeyFor(7));
    _clock.Advance(Limit);

    _left.Should().BeEmpty();
    _seats.Knows(Laptop, Game, Bob).Should().BeTrue();
  }

  [Fact]
  public void Leave_the_tap_to_players_who_come_back_after_many_others_went_away()
  {
    _end = AwayEnd.Left;
    for (var game = 1; game <= 1024; game++)
    {
      _seats.Show(Phone, game, Ann, shown: false);
      _seats.Closed(Phone);
    }
    _clock.Advance(TimeSpan.FromHours(1));
    _seats.Show(Laptop, Game, Bob, shown: true);   // one more: the old ones make room

    _seats.Show(Phone, 7, Ann, shown: true);

    _back.Should().BeEmpty();
  }

  [Fact]
  public void Not_mind_a_connection_that_never_spoke_for_a_seat()
  {
    _seats.Closed("a watcher");
    _clock.Advance(Limit);

    _left.Should().BeEmpty();
  }

  /// <summary>A clock that moves only when the test says so; a <c>Task.Delay(…, clock)</c> it passes goes on before <see cref="Advance"/> returns.</summary>
  internal sealed class SteppedClock : TimeProvider
  {
    private readonly List<Timer> _timers = [];
    private DateTimeOffset _now = new(2026, 12, 28, 20, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
      var timer = new Timer(this, callback, state);
      timer.Change(dueTime, period);
      return timer;
    }

    public void Advance(TimeSpan by)
    {
      _now += by;
      // A real timer fires with no synchronization context, not on the test's (xUnit's) one.
      var before = SynchronizationContext.Current;
      SynchronizationContext.SetSynchronizationContext(null);
      try
      {
        foreach (var timer in _timers.Where(t => t.Due <= _now).ToList())
          timer.Fire();
      }
      finally
      {
        SynchronizationContext.SetSynchronizationContext(before);
      }
    }

    private sealed class Timer(SteppedClock clock, TimerCallback callback, object? state) : ITimer
    {
      public DateTimeOffset? Due { get; private set; }

      public bool Change(TimeSpan dueTime, TimeSpan period)
      {
        Due = dueTime == Timeout.InfiniteTimeSpan ? null : clock._now + dueTime;
        if (!clock._timers.Contains(this))
          clock._timers.Add(this);
        return true;
      }

      public void Fire()
      {
        Due = null;
        callback(state);
      }

      public void Dispose() => clock._timers.Remove(this);

      public ValueTask DisposeAsync()
      {
        Dispose();
        return ValueTask.CompletedTask;
      }
    }
  }
}
