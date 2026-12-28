using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.ChangeBotLevel;
using Hoss.Features.GetGame;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

public class ChangeBotLevelShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Change_the_level_of_the_bot_in_the_seat_and_append_BotTookSeat()
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);
    await Host.AddBotAsync(gameId, ann.PlayerId, Team.EastWest, BotLevel.Easy);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new ChangeBotLevelRequest(1, BotLevel.Medium)).ToUrl($"/api/games/{gameId}/players/{ann.PlayerId}/bot-level");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<ChangeBotLevelResponse>()).Should().Be(new ChangeBotLevelResponse(gameId, Seat: 1, Name: "Ada", BotLevel.Medium));
    (await EventsOf(gameId)).Last().Should().Be(new V1.BotTookSeat(new Seat(1), "Ada", BotLevel.Medium, new PlayerId(ann.PlayerId)));
    tracked.SingleGameChanged().Should().Be(new GameChanged(gameId));

    var bot = (await Host.GetAsJson<GameResponse>($"/api/games/{gameId}"))!.Players.Single(p => p.Seat == 1);
    (bot.PlayerId, bot.Name, bot.Bot, bot.Ready, bot.Left).Should().Be((2, "Ada", BotLevel.Medium, true, false));
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_for_a_seat_without_a_bot()
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new ChangeBotLevelRequest(0, BotLevel.Medium)).ToUrl($"/api/games/{gameId}/players/{ann.PlayerId}/bot-level");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(SeatNotABot));
    (await EventsOf(gameId)).Should().HaveCount(2);
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }
}
