using Hoss.Domain;
using Hoss.Features.AddBot;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests.Features.AddBot;

public class AddBotDeciderShould
{
  private static readonly PlayerId Ann = new(1);

  private static IReadOnlyList<object> Add(HossGame state, Team team, BotLevel level = BotLevel.Easy, int by = 1) =>
    AddBotDecider.Decide(new Hoss.Features.AddBot.AddBot(new PlayerId(by), team, level), state);

  private static V1.BotSeated Bot(int id, string name, Team team, int seat, BotLevel level = BotLevel.Easy) =>
    new(new PlayerId(id), name, team, new Seat(seat), level);

  private static readonly V1.PlayerJoined AnnSeated = Joined(1, "Ann", Team.NorthSouth, 0);

  [Theory]
  [InlineData(Team.NorthSouth, 2, BotLevel.Easy)]
  [InlineData(Team.EastWest, 1, BotLevel.Medium)]
  [InlineData(Team.EastWest, 1, BotLevel.Hard)]
  public void Seat_the_bot_at_the_lowest_free_seat_of_its_team_with_its_level(Team team, int seat, BotLevel level) =>
    Add(Given(Created, AnnSeated), team, level).Should().Equal(Bot(2, "Ada", team, seat, level));

  [Fact]
  public void Give_the_bot_the_next_id_in_join_order() =>
    Add(Given(Created, AnnSeated, Joined(2, "Bob", Team.EastWest, 1)), Team.NorthSouth)
      .Should().Equal(Bot(3, "Ada", Team.NorthSouth, 2));

  [Fact]
  public void Give_each_bot_a_name_no_other_bot_has() =>
    Add(Given(Created, AnnSeated, Bot(2, "Ada", Team.EastWest, 1)), Team.EastWest)
      .Should().Equal(Bot(3, "Bix", Team.EastWest, 3));

  [Fact]
  public void Skip_a_name_a_human_already_has_ignoring_case() =>
    Add(Given(Created, Joined(1, "ada", Team.NorthSouth, 0)), Team.EastWest)
      .Should().Equal(Bot(2, "Bix", Team.EastWest, 1));

  [Fact]
  public void Reject_a_bot_on_a_full_team() =>
    Add(Given(Created, Joined(1, "Ann", Team.EastWest, 1), Bot(2, "Ada", Team.EastWest, 3)), Team.EastWest)
      .Should().Equal(new TeamFull(Team.EastWest));

  [Fact]
  public void Reject_a_bot_once_the_table_is_full() =>
    Add(Given(FullTable), Team.NorthSouth).Should().Equal(new TeamFull(Team.NorthSouth));

  /// <summary>
  /// A seated person always adds the bot, so a table of three bots can't be reached over HTTP: the rule is judged on
  /// the table before the caller, and this caller (id 9) is nobody at it.
  /// </summary>
  [Fact]
  public void Reject_a_bot_taking_the_last_seat_when_no_human_is_seated() =>
    Add(Given(Created, Bot(1, "Ada", Team.NorthSouth, 0), Bot(2, "Bix", Team.EastWest, 1), Bot(3, "Cleo", Team.NorthSouth, 2)), Team.EastWest, by: 9)
      .Should().Equal(new BotsNeedAHuman());

  [Fact]
  public void Let_a_bot_take_the_last_seat_next_to_the_person_adding_it() =>
    Add(Given(Created, AnnSeated, Bot(2, "Ada", Team.EastWest, 1), Bot(3, "Bix", Team.NorthSouth, 2)), Team.EastWest)
      .Should().Equal(Bot(4, "Cleo", Team.EastWest, 3));

  [Fact]
  public void Reject_an_unknown_level() =>
    Add(Given(Created, AnnSeated), Team.NorthSouth, (BotLevel)7).Should().Equal(new UnknownBotLevel((BotLevel)7));

  [Fact]
  public void Reject_a_bot_added_by_someone_not_seated() =>
    Add(Given(Created, AnnSeated), Team.EastWest, by: 9).Should().Equal(new PlayerNotInGame(new PlayerId(9)));

  [Fact]
  public void Reject_a_bot_added_in_a_bot_s_name() =>
    Add(Given(Created, AnnSeated, Bot(2, "Ada", Team.EastWest, 1)), Team.EastWest, by: 2).Should().Equal(new NotAPerson(new PlayerId(2)));

  [Fact]
  public void Reject_a_bot_added_by_a_player_who_left() =>
    Add(Given([.. FullTable, new V1.PlayerLeft(Ann, new Seat(0))]), Team.NorthSouth).Should().Equal(new PlayerLeftTheGame(Ann));
}
