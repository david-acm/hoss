using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.GetGame;
using Hoss.Features.Rematch;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

public class RematchShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private const int Finished = 515_151;

  [Fact]
  public async Task Open_the_next_game_once_with_the_same_table_and_send_everyone_there()
  {
    await Host.SeedGameAsync(Finished, Seeded.Won);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Url($"/api/games/{Finished}/players/{Seeded.Bob.Value}/rematch");
      s.StatusCodeShouldBeOk();
    });

    var rematch = (await result.ReadAsJsonAsync<RematchResponse>())!;
    rematch.GameId.Should().Be(Finished);
    (await EventsOf(Finished)).Last().Should().Be(new V1.RematchStarted(new GameId(rematch.RematchGameId)));
    tracked.Executed.SingleMessage<GameChanged>().Should().Be(new GameChanged(Finished));

    var next = (await Host.GetAsJson<GameResponse>($"/api/games/{rematch.RematchGameId}"))!;
    next.Stage.Should().Be(GameStage.Lobby);
    next.Players.Should().BeEquivalentTo(
    [
      new PlayerView(1, "Ann", Team.NorthSouth, 0, false, 0), new PlayerView(2, "Bob", Team.EastWest, 1, false, 0),
      new PlayerView(3, "Cid", Team.NorthSouth, 2, false, 0), new PlayerView(4, "Dee", Team.EastWest, 3, false, 0),
    ]);
    (await Host.GetAsJson<GameResponse>($"/api/games/{Finished}"))!.RematchGameId.Should().Be(rematch.RematchGameId);

    // A later press joins the same rematch: same code, nothing appended, nothing pushed.
    var (again, trackedAgain) = await TrackScenarioAsync(s =>
    {
      s.Post.Url($"/api/games/{Finished}/players/{Seeded.Cid.Value}/rematch");
      s.StatusCodeShouldBeOk();
    });
    (await again.ReadAsJsonAsync<RematchResponse>()).Should().Be(rematch);
    (await EventsOf(Finished)).OfType<V1.RematchStarted>().Should().ContainSingle();
    trackedAgain.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_before_the_game_is_over()
  {
    await Host.SeedGameAsync(Finished, Seeded.FirstHandSet);
    var before = (await EventsOf(Finished)).Count;

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Url($"/api/games/{Finished}/players/{Seeded.Ann.Value}/rematch");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(WrongStage));
    (await EventsOf(Finished)).Should().HaveCount(before);
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }
}
