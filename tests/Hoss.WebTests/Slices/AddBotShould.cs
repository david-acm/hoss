using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.AddBot;
using Hoss.Features.GetGame;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

public class AddBotShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Seat_the_bot_ready_and_append_BotSeated()
  {
    var gameId = await Host.CreateGameAsync();
    await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new AddBot(Team.EastWest, BotLevel.Medium)).ToUrl($"/api/games/{gameId}/bots");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<AddBotResponse>()).Should()
      .Be(new AddBotResponse(gameId, PlayerId: 2, Team.EastWest, Seat: 1, Name: "Ada", BotLevel.Medium));
    (await EventsOf(gameId)).Last().Should().Be(new V1.BotSeated(new PlayerId(2), "Ada", Team.EastWest, new Seat(1), BotLevel.Medium));
    tracked.Executed.SingleMessage<GameChanged>().Should().Be(new GameChanged(gameId));

    var view = (await Host.GetAsJson<GameResponse>($"/api/games/{gameId}"))!;
    view.Players.Select(p => (p.Name, p.Ready, p.Bot)).Should().Equal(("Ann", false, null), ("Ada", true, BotLevel.Medium));
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_when_a_bot_would_fill_a_table_without_a_human()
  {
    var gameId = await Host.CreateGameAsync();
    foreach (var team in new[] { Team.NorthSouth, Team.EastWest, Team.NorthSouth })
      await Host.AddBotAsync(gameId, team, BotLevel.Easy);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new AddBot(Team.EastWest, BotLevel.Easy)).ToUrl($"/api/games/{gameId}/bots");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(BotsNeedAHuman));
    (await EventsOf(gameId)).Should().HaveCount(4);
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }
}
