using Hoss.Domain;
using Hoss.Features.JoinGame;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests.Features.JoinGame;

public class JoinGameDeciderShould
{
  private const string TokenHash = "C0FFEE";

  private static IReadOnlyList<object> Join(HossGame state, string name, Team team) =>
    JoinGameDecider.Decide(new Hoss.Features.JoinGame.JoinGame(name, team), TokenHash, state);

  /// <summary>What a join appends now: the seat with the hash of the token the endpoint drew.</summary>
  private static object Took(int id, string name, Team team, int seat) => JoinedV2(id, name, team, seat, TokenHash);

  [Theory]
  [InlineData(Team.NorthSouth, 0)]
  [InlineData(Team.EastWest, 1)]
  public void Seat_the_first_player_of_a_team_at_its_lowest_seat(Team team, int seat) =>
    Join(Given(Created), "Ann", team).Should().Equal(Took(1, "Ann", team, seat));

  [Fact]
  public void Seat_the_second_player_of_a_team_at_its_other_seat_with_the_next_id() =>
    Join(Given(Created, Joined(1, "Ann", Team.NorthSouth, 0), Joined(2, "Bob", Team.EastWest, 1)), "Cid", Team.NorthSouth)
      .Should().Equal(Took(3, "Cid", Team.NorthSouth, 2));

  [Fact]
  public void Trim_the_name() =>
    Join(Given(Created), "  Ann ", Team.EastWest).Should().Equal(Took(1, "Ann", Team.EastWest, 1));

  [Fact]
  public void Reject_a_third_player_on_a_team() =>
    Join(Given(Created, Joined(1, "Ann", Team.EastWest, 1), Joined(2, "Bob", Team.EastWest, 3)), "Cid", Team.EastWest)
      .Should().Equal(new TeamFull(Team.EastWest));

  [Fact]
  public void Reject_a_fifth_player() =>
    Join(Given(FullTable), "Eve", Team.NorthSouth).Should().Equal(new TeamFull(Team.NorthSouth));

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void Reject_a_blank_name(string name) =>
    Join(Given(Created), name, Team.NorthSouth).Should().Equal(new PlayerNameRequired());

  [Fact]
  public void Reject_a_name_already_at_the_table_ignoring_case_and_spaces() =>
    Join(Given(Created, Joined(1, "Ann", Team.NorthSouth, 0)), " ann ", Team.EastWest)
      .Should().Equal(new PlayerNameTaken("ann"));

  [Fact]
  public void Store_the_name_cleaned_of_invisible_characters_and_extra_spaces() =>
    Join(Given(Created), " A\u200Bnn   \u202EMarie ", Team.EastWest).Should().Equal(Took(1, "Ann Marie", Team.EastWest, 1));

  [Fact]
  public void Reject_a_name_longer_than_thirty_characters() =>
    Join(Given(Created), new string('a', 31), Team.NorthSouth).Should().Equal(new PlayerNameTooLong(31, 30));

  [Fact]
  public void Reject_a_name_on_the_blocklist() =>
    Join(Given(Created), "b1tch", Team.NorthSouth).Should().Equal(new PlayerNameNotAllowed());

  [Fact]
  public void Reject_a_name_already_at_the_table_once_invisible_characters_are_removed() =>
    Join(Given(Created, Joined(1, "Ann", Team.NorthSouth, 0)), "A\u200Bnn", Team.EastWest)
      .Should().Equal(new PlayerNameTaken("Ann"));

  [Fact]
  public void Keep_the_seat_token_hash_on_the_seat() =>
    Given([Created, .. Join(Given(Created), "Ann", Team.NorthSouth)]).Player(new PlayerId(1))!.SeatTokenHash.Should().Be(TokenHash);
}
