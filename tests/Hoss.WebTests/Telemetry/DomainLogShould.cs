using Hoss.Features;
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
  public void Export_nothing_without_an_application_insights_connection_string() =>
    Host.Services.GetService<TracerProvider>().Should().BeNull();
}
