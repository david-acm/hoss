using Hoss.Domain;
using Hoss.Tables;
using static Hoss.Domain.HossEvents;

namespace Hoss.Tests.Tables;

/// <summary>
/// The count of tables in play (docs/table-limits.md): a table is one that changed in the last five minutes, is not won and still has
/// a person. A place is taken as the table is let in, so starts at the same moment never pass the limit.
/// </summary>
public class TablesInPlayShould
{
  private readonly ManualClock _clock = new();
  private readonly TablesInPlay _tables;

  public TablesInPlayShould() => _tables = new(_clock);

  private void Saw(int game, params object[] events)
  {
    foreach (var e in events)
      _tables.Saw(GameId.StreamKeyFor(game), e);
  }

  /// <summary>Opens a table with friends under one limit for every table.</summary>
  private bool Open(int game, int limit) =>
    _tables.TryOpen(new GameId(game), TableKind.Friends, new TableLimits(limit, limit)) == TableOpening.Opened;

  /// <summary>A bot table's start, as PlayWithBots appends it.</summary>
  private void Started(int game) => Saw(game, new V1.GameCreated(new GameId(game)), Joined(1, 0),
    new V1.BotSeated(new PlayerId(2), "Ada", Team.NorthSouth, new Seat(2), BotLevel.Easy), new V1.PlayerReady(new PlayerId(1)));

  private static V2.PlayerJoinedV2 Joined(int player, int seat) =>
    new(new PlayerId(player), $"P{player}", new Seat(seat).Team, new Seat(seat), "hash");

  private static V1.PlayerLeft Left(int player, int seat) => new(new PlayerId(player), new Seat(seat));

  [Fact]
  public void Turn_a_new_table_away_at_the_limit()
  {
    Started(1);

    Open(2, limit: 2).Should().BeTrue();
    Open(3, limit: 2).Should().BeFalse();
    _tables.Count.Should().Be(2, "a table turned away takes no place");
  }

  [Theory]
  [InlineData(1, TableOpening.BotsFull)]
  [InlineData(2, TableOpening.BotsFull)]
  [InlineData(3, TableOpening.AllFull)]
  [InlineData(4, TableOpening.AllFull)]
  public void Say_whether_friends_would_still_be_let_in_when_a_bot_table_is_turned_away(int inPlay, TableOpening expected)
  {
    foreach (var game in Enumerable.Range(1, inPlay))
      Started(game);

    _tables.TryOpen(new GameId(9), TableKind.Bots, new TableLimits(1, 3)).Should().Be(expected);
    _tables.Count.Should().Be(inPlay, "a table turned away takes no place");
  }

  [Fact]
  public void Always_have_room_for_friends_when_only_bot_tables_are_limited()
  {
    Started(1);

    _tables.TryOpen(new GameId(2), TableKind.Bots, new TableLimits(1, 0)).Should().Be(TableOpening.BotsFull);
    _tables.TryOpen(new GameId(3), TableKind.Friends, new TableLimits(1, 0)).Should().Be(TableOpening.Opened);
  }

  [Fact]
  public void Say_all_are_full_when_a_table_with_friends_is_turned_away()
  {
    Started(1);

    _tables.TryOpen(new GameId(2), TableKind.Friends, new TableLimits(1, 1)).Should().Be(TableOpening.AllFull);
  }

  [Fact]
  public void Let_every_table_in_without_a_limit()
  {
    foreach (var game in Enumerable.Range(1, 500))
      Open(game, limit: 0).Should().BeTrue();
  }

  [Fact]
  public void Never_pass_the_limit_when_many_start_at_the_same_moment()
  {
    var letIn = 0;

    Parallel.For(0, 1000, new() { MaxDegreeOfParallelism = 32 }, game =>
    {
      if (Open(game, limit: 35))
        Interlocked.Increment(ref letIn);
    });

    letIn.Should().Be(35);
    _tables.Count.Should().Be(35);
  }

  [Fact]
  public void Count_a_table_once_however_often_it_changes()
  {
    Open(7, limit: 9);
    Started(7);
    Saw(7, new V1.PlayerReady(new PlayerId(1)));

    _tables.Count.Should().Be(1);
  }

  [Fact]
  public void Free_the_place_of_a_table_nobody_touched_for_five_minutes()
  {
    Started(1);
    _clock.Advance(TablesInPlay.IdleAfter - TimeSpan.FromSeconds(1));
    _tables.Count.Should().Be(1);

    _clock.Advance(TimeSpan.FromSeconds(1));

    _tables.Count.Should().Be(0);
    Open(2, limit: 1).Should().BeTrue();
  }

  [Fact]
  public void Count_a_quiet_table_again_at_its_next_move()
  {
    Started(1);
    _clock.Advance(TablesInPlay.IdleAfter);
    Open(2, limit: 1).Should().BeTrue();

    Saw(1, new V1.PlayerReady(new PlayerId(1)));

    _tables.Count.Should().Be(2, "a game in play is never turned away, even past the limit");
  }

  [Fact]
  public void Free_the_place_of_a_start_that_was_never_saved_after_half_a_minute()
  {
    Open(1, limit: 1);
    _clock.Advance(TablesInPlay.StartingFor);

    Open(2, limit: 1).Should().BeTrue();
  }

  [Fact]
  public void Free_the_place_as_the_game_is_won_and_not_take_it_back_for_the_rematch_press()
  {
    Started(1);
    Saw(1, new V1.GameWon(Team.NorthSouth));
    _tables.Count.Should().Be(0);

    Saw(1, new V1.RematchStarted(new GameId(2)));

    _tables.Count.Should().Be(0);
  }

  [Fact]
  public void Not_count_a_long_finished_game_for_its_rematch_press()
  {
    Saw(1, new V1.RematchStarted(new GameId(2)));

    _tables.Count.Should().Be(0);
  }

  [Fact]
  public void Count_a_rematch_as_a_table()
  {
    Saw(2, new V1.GameCreated(new GameId(2)), Joined(1, 0));

    _tables.Count.Should().Be(1);
  }

  [Fact]
  public void Free_the_place_once_the_last_person_leaves_even_while_the_bots_play_on_to_that_seat()
  {
    Started(1);
    Saw(1, Left(1, 0));
    _tables.Count.Should().Be(0);

    Saw(1, new V1.BidPlaced(new PlayerId(2), Bid.Pass));
    _tables.Count.Should().Be(0);

    Saw(1, new V1.PlayerReturned(new PlayerId(1), new Seat(0)));
    _tables.Count.Should().Be(1);
  }

  [Fact]
  public void Keep_the_place_while_another_person_is_still_seated()
  {
    Saw(1, new V1.GameCreated(new GameId(1)), Joined(1, 0), Joined(2, 1), Left(1, 0));

    _tables.Count.Should().Be(1);
  }

  [Fact]
  public void Ignore_streams_that_are_no_game()
  {
    _tables.Saw("feedback-0f8fad5b-d9cb-469f-a165-70867728950e", new object());

    _tables.Count.Should().Be(0);
  }

  [Fact]
  public void Take_a_stored_table_back_after_a_restart_and_count_it_once()
  {
    var game = HossGame.Fold(null, [new V1.GameCreated(new GameId(1)), Joined(1, 0), Joined(2, 1)]);

    _tables.Restore(game);
    _tables.Restore(game);
    _tables.Count.Should().Be(1);

    Saw(1, Left(1, 0));
    _tables.Count.Should().Be(1);
    Saw(1, Left(2, 1));
    _tables.Count.Should().Be(0, "it knows who sat there before the restart");
  }

  [Fact]
  public void Not_take_back_a_won_table_nor_one_everybody_left()
  {
    var game = HossGame.Fold(null, [new V1.GameCreated(new GameId(1)), Joined(1, 0)]);

    _tables.Restore(HossGame.Fold(game, [new V1.GameWon(Team.NorthSouth)]));
    _tables.Restore(HossGame.Fold(null, [new V1.GameCreated(new GameId(2)), Joined(1, 0), Left(1, 0)]));

    _tables.Count.Should().Be(0);
  }

  private sealed class ManualClock : TimeProvider
  {
    private DateTimeOffset _now = new(2026, 12, 22, 20, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
  }
}
