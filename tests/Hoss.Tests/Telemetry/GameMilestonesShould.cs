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
  public void Log_a_person_joining_by_seat_and_team_but_not_their_name()
  {
    Milestones.Log("hoss-123456", new V2.PlayerJoinedV2(new PlayerId(1), "Ann", Team.NorthSouth, new Seat(1), "hash"));

    var properties = _log.Entries.Should().ContainSingle().Subject.Properties;
    properties.Should().Contain("Milestone", "PlayerJoined").And.Contain("GameId", 123456).And.Contain("Seat", 1)
      .And.Contain("Team", Team.NorthSouth);
    properties.Values.Should().NotContain("Ann").And.NotContain("hash");
  }

  [Fact]
  public void Log_a_person_joining_before_seat_tokens_but_not_their_name()
  {
    Milestones.Log("hoss-123456", new V1.PlayerJoined(new PlayerId(1), "Ann", Team.NorthSouth, new Seat(1)));

    var properties = _log.Entries.Should().ContainSingle().Subject.Properties;
    properties.Should().Contain("Milestone", "PlayerJoined").And.Contain("Seat", 1);
    properties.Values.Should().NotContain("Ann");
  }

  [Fact]
  public void Log_a_dealt_hand_by_its_number_and_dealer_but_not_the_cards()
  {
    Milestones.Log("hoss-123456", new V1.HandDealt(1, new Seat(2), new Dictionary<Seat, IReadOnlyList<Card>>()));

    _log.Entries.Should().ContainSingle().Which.Properties.Should()
      .Contain("Milestone", "HandDealt").And.Contain("GameId", 123456).And.Contain("HandNumber", 1).And.Contain("Dealer", 2)
      .And.NotContainKey("Hands");
  }

  [Fact]
  public void Log_a_scored_hand_with_the_team_and_points()
  {
    Milestones.Log("hoss-123456", new V1.HandScored(Team.EastWest, 3, new GameScore(0, 3)));

    _log.Entries.Should().ContainSingle().Which.Properties.Should()
      .Contain("Milestone", "HandScored").And.Contain("GameId", 123456).And.Contain("Team", Team.EastWest).And.Contain("Points", 3);
  }

  [Fact]
  public void Log_a_rematch_with_the_new_game_code()
  {
    Milestones.Log("hoss-123456", new V1.RematchStarted(new GameId(654321)));

    _log.Entries.Should().ContainSingle().Which.Properties.Should()
      .Contain("Milestone", "RematchStarted").And.Contain("GameId", 123456).And.Contain("NewGameId", 654321);
  }

  [Fact]
  public void Log_a_stand_in_bot_by_seat_and_level_but_not_its_name()
  {
    Milestones.Log("hoss-123456", new V1.BotTookSeat(new Seat(3), "Medium Bot", BotLevel.Medium, new PlayerId(1)));

    var properties = _log.Entries.Should().ContainSingle().Subject.Properties;
    properties.Should().Contain("Milestone", "BotTookSeat").And.Contain("Seat", 3).And.Contain("Level", BotLevel.Medium);
    properties.Values.Should().NotContain("Medium Bot");
  }

  [Fact]
  public void Log_a_player_returning_by_seat()
  {
    Milestones.Log("hoss-123456", new V1.PlayerReturned(new PlayerId(2), new Seat(2)));

    _log.Entries.Should().ContainSingle().Which.Properties.Should()
      .Contain("Milestone", "PlayerReturned").And.Contain("GameId", 123456).And.Contain("Seat", 2);
  }

  [Fact]
  public void Not_log_moves_within_a_hand()
  {
    Milestones.Log("hoss-123456", new V1.PlayerReady(new PlayerId(1)));
    Milestones.Log("hoss-123456", new V1.TrickWon(new Seat(1)));

    _log.Entries.Should().BeEmpty();
  }

  [Fact]
  public void Log_feedback_by_category_game_and_stage_but_not_its_text()
  {
    var id = Guid.NewGuid();
    Milestones.Log(FeedbackEvents.StreamKeyFor(id), new FeedbackEvents.V1.FeedbackSubmitted(id, "The PLAY button is too small",
      FeedbackCategory.Bug, "/games/123456/play", 123456, GameStage.Playing, "wood", "390x844", "Mozilla/5.0"));

    var properties = _log.Entries.Should().ContainSingle().Subject.Properties;
    properties.Should().Contain("Milestone", "FeedbackSubmitted").And.Contain("Category", FeedbackCategory.Bug)
      .And.Contain("GameId", 123456).And.Contain("Stage", GameStage.Playing).And.Contain("FeedbackId", id);
    properties.Values.Should().NotContain("The PLAY button is too small");
  }

  [Fact]
  public void Log_feedback_sent_away_from_a_table_without_a_game()
  {
    var id = Guid.NewGuid();
    Milestones.Log(FeedbackEvents.StreamKeyFor(id),
      new FeedbackEvents.V1.FeedbackSubmitted(id, "Hi", FeedbackCategory.Idea, "/", null, null, null, null, null));

    _log.Entries.Should().ContainSingle().Which.Properties.Should()
      .Contain("Milestone", "FeedbackSubmitted").And.Contain("Category", FeedbackCategory.Idea).And.Contain("GameId", null);
  }

  [Fact]
  public void Log_feedback_with_the_visit_it_was_sent_from()
  {
    var id = Guid.NewGuid();
    var visit = Guid.NewGuid();
    Milestones.Log(FeedbackEvents.StreamKeyFor(id), new FeedbackEvents.V2.FeedbackSubmittedV2(id, "Secret words",
      FeedbackCategory.Other, "/", null, null, "neon", "390x844", "Mozilla/5.0", visit));

    var properties = _log.Entries.Should().ContainSingle().Subject.Properties;
    properties.Should().Contain("Milestone", "FeedbackSubmitted").And.Contain("FeedbackId", id).And.Contain("VisitId", visit);
    properties.Values.Should().NotContain("Secret words");
  }
}
