using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.GetGame;
using Hoss.Features.ReturnToSeat;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

public class ReturnToSeatShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Give_the_seat_back_and_append_PlayerReturned()
  {
    var (gameId, ann, bob, _, dee) = await Host.ReadyTableAsync();
    await Host.DealAsync(gameId, bob.PlayerId);
    await Host.LeaveAsync(gameId, dee.PlayerId);
    await Host.ReplaceWithBotAsync(gameId, ann.PlayerId, seat: 3, BotLevel.Medium);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Url($"/api/games/{gameId}/players/{dee.PlayerId}/return");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<ReturnToSeatResponse>()).Should().Be(new ReturnToSeatResponse(gameId, dee.PlayerId, Seat: 3));
    (await EventsOf(gameId)).Last().Should().Be(new V1.PlayerReturned(new PlayerId(dee.PlayerId), new Seat(3)));
    tracked.SingleGameChanged().Should().Be(new GameChanged(gameId));

    var view = (await Host.GetAsJson<GameResponse>($"/api/games/{gameId}?playerId={dee.PlayerId}"))!;
    var seat = view.Players.Single(p => p.Seat == 3);
    (seat.Name, seat.Bot, seat.Left).Should().Be(("Dee", null, false));
    view.Hand.Should().HaveCount(6);
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_for_a_player_who_did_not_leave()
  {
    var (gameId, ann, bob, _, _) = await Host.ReadyTableAsync();
    await Host.DealAsync(gameId, bob.PlayerId);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Url($"/api/games/{gameId}/players/{ann.PlayerId}/return");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(PlayerNotLeft));
    (await EventsOf(gameId)).Last().Should().BeOfType<V1.HandDealt>();
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }
}
