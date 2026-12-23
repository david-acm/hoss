using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.SubmitFeedback;
using Hoss.Telemetry;
using Hoss.WebTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Trace;

namespace Hoss.WebTests.Telemetry;

/// <summary>
/// The domain signal docs/telemetry.md queries. Pinned through the real endpoints: HotDice lost its game-event
/// telemetry silently in a migration (farkle #406); here a refactor that drops a line fails a test.
/// </summary>
public class DomainLogShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Log_a_rejected_command_with_the_rule_it_broke()
  {
    var gameId = await Host.CreateGameAsync();

    await TrackScenarioAsync(s =>
    {
      s.Post.Url($"/api/games/{gameId}/players/7/ready");
      s.StatusCodeShouldBe(400);
    });

    Logs.For<Rejection>().Should().ContainSingle().Which.Properties.Should()
      .Contain("RuleBroken", "PlayerNotInGame").And.Contain("GameId", gameId);
  }

  [Fact]
  public async Task Log_a_created_game_once_it_commits()
  {
    var gameId = await Host.CreateGameAsync();

    Logs.For<GameMilestones>().Should().ContainSingle().Which.Properties.Should()
      .Contain("Milestone", "GameCreated").And.Contain("GameId", gameId);
  }

  [Fact]
  public async Task Log_a_feedback_submission_without_its_text()
  {
    var gameId = await Host.CreateGameAsync();
    Logs.Clear();

    await TrackScenarioAsync(s =>
    {
      s.Post.Json(new SubmitFeedback("Secret words", FeedbackCategory.Idea, GameId: gameId, Stage: GameStage.Lobby)).ToUrl("/api/feedback");
      s.StatusCodeShouldBeOk();
    });

    var properties = Logs.For<GameMilestones>().Should().ContainSingle().Subject.Properties;
    properties.Should().Contain("Milestone", "FeedbackSubmitted").And.Contain("Category", FeedbackCategory.Idea)
      .And.Contain("GameId", gameId).And.Contain("Stage", GameStage.Lobby);
    properties.Values.Should().NotContain("Secret words");
  }

  [Fact]
  public async Task Log_a_feedback_submission_with_the_id_the_inbox_keeps()
  {
    var (result, _) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new SubmitFeedback("Secret words", FeedbackCategory.Bug)).ToUrl("/api/feedback");
      s.StatusCodeShouldBeOk();
    });
    var feedbackId = (await result.ReadAsJsonAsync<SubmitFeedbackResponse>())!.FeedbackId;

    Logs.For<GameMilestones>().Should().ContainSingle().Which.Properties.Should()
      .Contain("Milestone", "FeedbackSubmitted").And.Contain("FeedbackId", feedbackId);
  }

  [Fact]
  public async Task Log_a_person_joining_by_seat_and_team_without_their_name()
  {
    var gameId = await Host.CreateGameAsync();
    Logs.Clear();

    await Host.JoinAsync(gameId, "Ann Example", Team.EastWest);

    var properties = Logs.For<GameMilestones>().Should().ContainSingle().Subject.Properties;
    properties.Should().Contain("Milestone", "PlayerJoined").And.Contain("GameId", gameId).And.Contain("Team", Team.EastWest)
      .And.ContainKey("Seat");
    properties.Values.Should().NotContain("Ann Example");
  }

  [Fact]
  public async Task Write_a_milestone_in_the_visit_whose_request_caused_it()
  {
    var visit = Guid.NewGuid();

    await TrackScenarioAsync(s =>
    {
      s.WithRequestHeader(Hoss.Features.Usage.Visit.Header, visit.ToString());
      s.Post.Url("/api/games");
      s.StatusCodeShouldBeOk();
    });

    Logs.For<GameMilestones>().Should().ContainSingle().Which.Visit.Should().Be(visit);
  }

  [Fact]
  public async Task Write_a_milestone_with_the_device_whose_request_caused_it()
  {
    var visit = Guid.NewGuid();
    var device = Guid.NewGuid();

    await TrackScenarioAsync(s =>
    {
      s.WithRequestHeader(Hoss.Features.Usage.Visit.Header, visit.ToString());
      s.WithRequestHeader(Hoss.Features.Usage.Device.Header, device.ToString());
      s.Post.Url("/api/games");
      s.StatusCodeShouldBeOk();
    });

    var line = Logs.For<GameMilestones>().Should().ContainSingle().Subject;
    line.Visit.Should().Be(visit);
    line.Device.Should().Be(device);
  }

  [Fact]
  public async Task Write_a_milestone_in_no_visit_when_the_request_names_none_or_a_bad_one()
  {
    await TrackScenarioAsync(s =>
    {
      s.WithRequestHeader(Hoss.Features.Usage.Visit.Header, "Ann Example");
      s.Post.Url("/api/games");
      s.StatusCodeShouldBeOk();
    });

    Logs.For<GameMilestones>().Should().ContainSingle().Which.Visit.Should().BeNull();
  }

  [Fact]
  public async Task Log_feedback_with_the_visit_it_names()
  {
    var visit = Guid.NewGuid();

    await TrackScenarioAsync(s =>
    {
      s.Post.Json(new SubmitFeedback("Secret words", VisitId: visit)).ToUrl("/api/feedback");
      s.StatusCodeShouldBeOk();
    });

    Logs.For<GameMilestones>().Should().ContainSingle().Which.Properties.Should().Contain("VisitId", visit);
  }

  [Fact]
  public void Export_nothing_without_an_application_insights_connection_string() =>
    Host.Services.GetService<TracerProvider>().Should().BeNull();
}
