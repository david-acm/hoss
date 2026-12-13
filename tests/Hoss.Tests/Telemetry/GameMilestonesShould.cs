using Hoss.Domain;
using Hoss.Telemetry;
using Microsoft.Extensions.Logging;
using static Hoss.Domain.HossEvents;

namespace Hoss.Tests.Telemetry;

public class GameMilestonesShould
{
  private readonly RecordingLogger<GameMilestones> _log = new();

  private GameMilestones Milestones => new(_log);

  [Fact]
  public void Log_a_created_game_with_its_code()
  {
    Milestones.Log("hoss-123456", new V1.GameCreated(new GameId(123456)));

    var entry = _log.Entries.Should().ContainSingle().Subject;
    entry.Level.Should().Be(LogLevel.Information);
    entry.Properties.Should().Contain("Milestone", "GameCreated").And.Contain("GameId", 123456);
  }

  [Fact]
  public void Log_a_won_game_with_the_winning_team()
  {
    Milestones.Log("hoss-123456", new V1.GameWon(Team.EastWest));

    _log.Entries.Should().ContainSingle().Which.Properties.Should()
      .Contain("Milestone", "GameWon").And.Contain("GameId", 123456).And.Contain("Team", Team.EastWest);
  }

  [Fact]
  public void Log_a_seated_bot_by_seat_and_level_but_not_its_name()
  {
    Milestones.Log("hoss-123456", new V1.BotSeated(new PlayerId(3), "Easy Bot", Team.NorthSouth, new Seat(3), BotLevel.Easy));

    var properties = _log.Entries.Should().ContainSingle().Subject.Properties;
    properties.Should().Contain("Milestone", "BotSeated").And.Contain("Seat", 3).And.Contain("Level", BotLevel.Easy);
    properties.Values.Should().NotContain("Easy Bot");
  }

  [Fact]
  public void Log_a_player_leaving_by_seat()
  {
    Milestones.Log("hoss-123456", new V1.PlayerLeft(new PlayerId(2), new Seat(2)));

    _log.Entries.Should().ContainSingle().Which.Properties.Should()
      .Contain("Milestone", "PlayerLeft").And.Contain("GameId", 123456).And.Contain("Seat", 2);
  }

  [Fact]
  public void Not_log_a_player_name()
  {
    Milestones.Log("hoss-123456", new V1.PlayerJoined(new PlayerId(1), "Ann", Team.NorthSouth, new Seat(1)));

    _log.Entries.Should().BeEmpty();
  }
}
