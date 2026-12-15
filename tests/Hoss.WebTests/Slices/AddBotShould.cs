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
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new AddBotRequest(Team.EastWest, BotLevel.Medium)).ToUrl($"/api/games/{gameId}/players/{ann.PlayerId}/bots");
      s.WithRequestHeader(SeatToken.Header, ann.SeatToken);
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<AddBotResponse>()).Should()
      .Be(new AddBotResponse(gameId, PlayerId: 2, Team.EastWest, Seat: 1, Name: "Ada", BotLevel.Medium));
    (await EventsOf(gameId)).Last().Should().Be(new V1.BotSeated(new PlayerId(2), "Ada", Team.EastWest, new Seat(1), BotLevel.Medium));
    tracked.SingleGameChanged().Should().Be(new GameChanged(gameId));

    var view = (await Host.GetAsJson<GameResponse>($"/api/games/{gameId}"))!;
    view.Players.Select(p => (p.Name, p.Ready, p.Bot)).Should().Equal(("Ann", false, null), ("Ada", true, BotLevel.Medium));
  }

  /// <summary>The Hard level needs no flag on the server: asked for, it is seated and stored.</summary>
  [Fact]
  public async Task Seat_a_Hard_bot_and_store_its_level()
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);

    var (result, _) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new AddBotRequest(Team.EastWest, BotLevel.Hard)).ToUrl($"/api/games/{gameId}/players/{ann.PlayerId}/bots");
      s.WithRequestHeader(SeatToken.Header, ann.SeatToken);
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<AddBotResponse>())!.Level.Should().Be(BotLevel.Hard);
    (await EventsOf(gameId)).Last().Should().Be(new V1.BotSeated(new PlayerId(2), "Ada", Team.EastWest, new Seat(1), BotLevel.Hard));
    var view = (await Host.GetAsJson<GameResponse>($"/api/games/{gameId}"))!;
    view.Players.Single(p => p.Name == "Ada").Bot.Should().Be(BotLevel.Hard);
  }

  [Fact]
  public async Task Answer_403_and_append_nothing_without_the_seat_token()
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new AddBotRequest(Team.EastWest, BotLevel.Easy)).ToUrl($"/api/games/{gameId}/players/{ann.PlayerId}/bots");
      s.WithRequestHeader(SeatToken.Header, "");
      s.StatusCodeShouldBe(403);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(SeatGuard.Title);
    (await EventsOf(gameId)).Should().HaveCount(2);
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_for_a_bot_added_by_someone_not_seated()
  {
    var gameId = await Host.CreateGameAsync();
    await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new AddBotRequest(Team.EastWest, BotLevel.Easy)).ToUrl($"/api/games/{gameId}/players/9/bots");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(PlayerNotInGame));
    (await EventsOf(gameId)).Should().HaveCount(2);
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }
}
