using Hoss.Domain;
using Hoss.Features.AddBot;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests.Features.AddBot;

public class AddBotDeciderShould
{
  private static IReadOnlyList<object> Add(HossGame state, Team team, BotLevel level = BotLevel.Easy) =>
    AddBotDecider.Decide(new Hoss.Features.AddBot.AddBot(team, level), state);

  private static V1.BotSeated Bot(int id, string name, Team team, int seat, BotLevel level = BotLevel.Easy) =>
    new(new PlayerId(id), name, team, new Seat(seat), level);

  [Theory]
  [InlineData(Team.NorthSouth, 0, BotLevel.Easy)]
  [InlineData(Team.EastWest, 1, BotLevel.Medium)]
  public void Seat_the_bot_at_the_lowest_free_seat_of_its_team_with_its_level(Team team, int seat, BotLevel level) =>
    Add(Given(Created), team, level).Should().Equal(Bot(1, "Ada", team, seat, level));

  [Fact]
  public void Give_the_bot_the_next_id_in_join_order() =>
    Add(Given(Created, Joined(1, "Ann", Team.NorthSouth, 0)), Team.NorthSouth)
      .Should().Equal(Bot(2, "Ada", Team.NorthSouth, 2));

  [Fact]
  public void Give_each_bot_a_name_no_other_bot_has() =>
    Add(Given(Created, Joined(1, "Ann", Team.NorthSouth, 0), Bot(2, "Ada", Team.EastWest, 1)), Team.EastWest)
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

  [Fact]
  public void Reject_a_bot_taking_the_last_seat_when_no_human_is_seated() =>
    Add(Given(Created, Bot(1, "Ada", Team.NorthSouth, 0), Bot(2, "Bix", Team.EastWest, 1), Bot(3, "Cleo", Team.NorthSouth, 2)), Team.EastWest)
      .Should().Equal(new BotsNeedAHuman());

  [Fact]
  public void Let_a_bot_take_the_last_seat_next_to_a_human() =>
    Add(Given(Created, Joined(1, "Ann", Team.NorthSouth, 0), Bot(2, "Ada", Team.EastWest, 1), Bot(3, "Bix", Team.NorthSouth, 2)), Team.EastWest)
      .Should().Equal(Bot(4, "Cleo", Team.EastWest, 3));

  [Fact]
  public void Reject_an_unknown_level() =>
    Add(Given(Created), Team.NorthSouth, (BotLevel)7).Should().Equal(new UnknownBotLevel((BotLevel)7));
}
