using System.Text.Json;
using Hoss.Domain;

namespace Hoss.Tests.Domain;

public class ValueTypesShould
{
  [Fact]
  public void Seat_the_teams_alternately_round_the_table()
  {
    Seat.All.Select(s => s.Team).Should().Equal(Team.NorthSouth, Team.EastWest, Team.NorthSouth, Team.EastWest);
    Seat.Of(Team.NorthSouth).Should().Equal(new Seat(0), new Seat(2));
    Seat.Of(Team.EastWest).Should().Equal(new Seat(1), new Seat(3));
  }

  [Theory]
  [InlineData(-1)]
  [InlineData(4)]
  public void Reject_a_seat_off_the_table(int number) =>
    FluentActions.Invoking(() => new Seat(number)).Should().Throw<ArgumentOutOfRangeException>();

  [Fact]
  public void Key_the_stream_by_the_game_code() =>
    new GameId(4321).StreamKey.Should().Be("hoss-4321");

  private sealed record Sample(GameId Game, PlayerId Player, Seat Seat, Team Team);

  [Fact]
  public void Serialize_value_types_as_bare_numbers_and_enums_as_names()
  {
    var sample = new Sample(new GameId(77), new PlayerId(3), new Seat(2), Team.EastWest);

    var json = JsonSerializer.Serialize(sample);

    json.Should().Be("""{"Game":77,"Player":3,"Seat":2,"Team":"EastWest"}""");
    JsonSerializer.Deserialize<Sample>(json).Should().Be(sample);
  }
}
