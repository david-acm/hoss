using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.GetGame;
using Hoss.Features.LeaveGame;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

public class LeaveGameShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Mark_the_seat_left_and_append_PlayerLeft()
  {
    var (gameId, _, bob, _, dee) = await Host.ReadyTableAsync();
    await Host.DealAsync(gameId, bob.PlayerId);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Url($"/api/games/{gameId}/players/{dee.PlayerId}/leave");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<LeaveGameResponse>()).Should().Be(new LeaveGameResponse(gameId, dee.PlayerId, Seat: 3));
    (await EventsOf(gameId)).Last().Should().Be(new V1.PlayerLeft(new PlayerId(dee.PlayerId), new Seat(3)));
    tracked.SingleGameChanged().Should().Be(new GameChanged(gameId));

    var view = (await Host.GetAsJson<GameResponse>($"/api/games/{gameId}"))!;
    view.Players.Single(p => p.Seat == 3).Left.Should().BeTrue();
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_when_leaving_the_lobby()
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Url($"/api/games/{gameId}/players/{ann.PlayerId}/leave");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(GameNotInPlay));
    (await EventsOf(gameId)).Should().HaveCount(2);
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }
}
