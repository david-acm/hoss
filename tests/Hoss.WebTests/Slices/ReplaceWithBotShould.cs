using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.GetGame;
using Hoss.Features.ReplaceWithBot;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

public class ReplaceWithBotShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Give_the_left_seat_to_a_bot_and_append_BotTookSeat()
  {
    // Cid bids first, so the bot taking Dee's seat has nothing to do yet: the request cascades one GameChanged.
    var (gameId, ann, bob, _, dee) = await Host.ReadyTableAsync();
    await Host.DealAsync(gameId, bob.PlayerId);
    await Host.LeaveAsync(gameId, dee.PlayerId);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new ReplaceWithBotRequest(3, BotLevel.Easy)).ToUrl($"/api/games/{gameId}/players/{ann.PlayerId}/replace-with-bot");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<ReplaceWithBotResponse>()).Should().Be(new ReplaceWithBotResponse(gameId, Seat: 3, Name: "Ada", BotLevel.Easy));
    (await EventsOf(gameId)).Last().Should().Be(new V1.BotTookSeat(new Seat(3), "Ada", BotLevel.Easy, new PlayerId(ann.PlayerId)));
    tracked.SingleGameChanged().Should().Be(new GameChanged(gameId));

    var seat = (await Host.GetAsJson<GameResponse>($"/api/games/{gameId}"))!.Players.Single(p => p.Seat == 3);
    (seat.PlayerId, seat.Name, seat.Bot, seat.Left).Should().Be((dee.PlayerId, "Ada", BotLevel.Easy, true));
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_for_a_seat_whose_player_is_there()
  {
    var (gameId, ann, bob, _, _) = await Host.ReadyTableAsync();
    await Host.DealAsync(gameId, bob.PlayerId);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new ReplaceWithBotRequest(3, BotLevel.Easy)).ToUrl($"/api/games/{gameId}/players/{ann.PlayerId}/replace-with-bot");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(SeatNotLeft));
    (await EventsOf(gameId)).Last().Should().BeOfType<V1.HandDealt>();
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }
}
