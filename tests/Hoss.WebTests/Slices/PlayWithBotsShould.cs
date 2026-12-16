using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.GetGame;
using Hoss.Features.JoinGame;
using Hoss.Features.PlayWithBots;
using Hoss.WebTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using Polecat;
using Polecat.Linq;
using Wolverine.Tracking;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

public class PlayWithBotsShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Start_a_ready_table_of_bots_in_one_call_and_hand_the_person_their_seat_token()
  {
    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new Hoss.Features.PlayWithBots.PlayWithBots("Ana", BotLevel.Easy, Team.NorthSouth)).ToUrl(PlayWithBots.Route);
      s.StatusCodeShouldBeOk();
    });

    var joined = (await result.ReadAsJsonAsync<JoinGameResponse>())!;
    joined.Should().BeEquivalentTo(new { PlayerId = 1, Team = Team.NorthSouth, Seat = 0 });
    joined.SeatToken.Should().NotBeNullOrEmpty();
    (await EventsOf(joined.GameId)).Take(6).Select(e => e.GetType()).Should().Equal(
      typeof(V1.GameCreated), typeof(V2.PlayerJoinedV2), typeof(V1.BotSeated), typeof(V1.BotSeated), typeof(V1.BotSeated), typeof(V1.PlayerReady));
    tracked.Executed.MessagesOf<GameChanged>().Should().Contain(new GameChanged(joined.GameId), "the bots and the table hear of it");

    var seen = await Host.Scenario(s =>
    {
      s.Get.Url($"/api/games/{joined.GameId}?playerId={joined.PlayerId}");
      s.WithRequestHeader(SeatToken.Header, joined.SeatToken);
    });
    var game = (await seen.ReadAsJsonAsync<GameResponse>())!;
    game.Hand.Should().HaveCount(6, "the token proves the seat, and the bot on seat 1 has dealt");
    game.Players.Count(p => p.Bot == BotLevel.Easy).Should().Be(3);
  }

  [Fact]
  public async Task Answer_400_problem_details_and_start_no_game_for_a_missing_name()
  {
    var result = await Host.Scenario(s =>
    {
      s.Post.Json(new Hoss.Features.PlayWithBots.PlayWithBots(" ", BotLevel.Easy, Team.NorthSouth)).ToUrl(PlayWithBots.Route);
      s.StatusCodeShouldBe(400);
    });

    var problem = (await result.ReadAsJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>())!;
    problem.Title.Should().Be(nameof(PlayerNameRequired));
    problem.Detail.Should().Be("Enter your name first.");
    await using var session = Host.Services.GetRequiredService<IDocumentStore>().QuerySession();
    (await session.Events.QueryAllRawEvents().CountAsync()).Should().Be(0, "all or nothing: no game was started");
  }
}
