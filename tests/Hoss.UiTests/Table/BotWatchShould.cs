using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>When the page looks again at a table that waits for a bot, with no clock: what the page does then is SlowBotShould's.</summary>
public sealed class BotWatchShould
{
  private readonly BotWatch _watch = new();

  private static TableView View(GameResponse game) => TableView.For(game, playerId: 1);

  /// <summary>Ben, Cy and Dee are bots; Ana is the person at the table.</summary>
  private static GameResponse WithBots(GameResponse game, long version = 10) =>
    game with { Version = version, Players = [.. game.Players.Select(p => p.Seat == 0 ? p : p with { Bot = BotLevel.Hard })] };

  private static GameResponse Playing(int current) => Harness.Tables.Playing(hand: ["JH", "KS"], current, leader: 1, plays: [(1, "QS")]);

  [Fact]
  public void Look_again_at_a_bot_that_should_have_played_by_now() =>
    _watch.Follow(View(WithBots(Playing(current: 2)))).Should().Be(new BotCheck(Code, 10, BotWatch.Slow));

  [Fact]
  public void Give_a_bot_the_time_the_hand_summary_takes_before_it_deals() =>
    _watch.Follow(View(WithBots(Scored(dealer: 3))))!.For.Should().Be(BotWatch.SlowDeal);

  [Fact]
  public void Expect_the_first_deal_of_a_game_at_once() =>
    _watch.Follow(View(WithBots(Dealt(GameStage.ReadyToDeal, dealer: 3))))!.For.Should().Be(BotWatch.Slow);

  [Fact]
  public void Never_read_by_the_clock_while_a_person_is_to_move()
  {
    _watch.Follow(View(WithBots(Playing(current: 0)))).Should().BeNull("Ana takes as long as she likes");
    _watch.Follow(View(Playing(current: 2) with { Version = 11 })).Should().BeNull("Cy is a person here");
  }

  [Theory]
  [InlineData(GameStage.Lobby)]
  [InlineData(GameStage.Finished)]
  public void Expect_nothing_of_a_bot_outside_a_game_in_play(GameStage stage) =>
    _watch.Follow(View(WithBots(Playing(current: 2)) with { Stage = stage })).Should().BeNull();

  [Fact]
  public void Expect_the_pass_of_people_whose_time_to_answer_a_Hoss_runs_out() =>
    _watch.Follow(View(EveryoneAskedAboutDeesHoss(current: 0) with { Version = 10 })).Should().Be(new BotCheck(Code, 10, BotWatch.Slow));

  [Fact]
  public void Keep_one_wait_going_however_often_the_same_table_is_shown()
  {
    var game = WithBots(Playing(current: 2));
    var check = _watch.Follow(View(game))!;

    _watch.Follow(View(game)).Should().BeNull("its wait is running");
    _watch.StillDue(check).Should().BeTrue();
  }

  [Fact]
  public void Drop_the_wait_once_the_table_moves_on()
  {
    var check = _watch.Follow(View(WithBots(Playing(current: 2))))!;

    _watch.Follow(View(WithBots(Playing(current: 3), version: 11))).Should().Be(new BotCheck(Code, 11, BotWatch.Slow), "the next bot gets its own time");

    _watch.StillDue(check).Should().BeFalse();
    _watch.Again(check).Should().BeNull();
  }

  [Fact]
  public void Drop_the_wait_when_the_page_leaves()
  {
    var check = _watch.Follow(View(WithBots(Playing(current: 2))))!;

    _watch.Follow(null).Should().BeNull();

    _watch.StillDue(check).Should().BeFalse();
  }

  [Fact]
  public void Look_less_and_less_often_at_a_bot_that_really_is_slow()
  {
    var check = _watch.Follow(View(WithBots(Playing(current: 2))));
    var waits = new List<double>();
    for (var look = 0; look < 5 && check is not null; look++)
    {
      waits.Add(check.For.TotalSeconds);
      check = _watch.Again(check);
    }

    waits.Should().Equal(7, 14, 28, 30, 30);
  }

  [Fact]
  public void Look_again_after_the_same_wait_when_the_server_could_not_be_reached()
  {
    var check = _watch.Follow(View(WithBots(Playing(current: 2))))!;

    _watch.Again(check, reached: false).Should().Be(check);

    _watch.StillDue(check).Should().BeTrue();
    _watch.Again(check)!.For.Should().Be(2 * BotWatch.Slow, "this look did get through");
  }
}
