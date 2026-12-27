using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.CreateGame;
using Hoss.WebTests.Harness;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

public class CreateGameShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Start_a_stream_and_return_the_game_code()
  {
    var (result, _) = await TrackScenarioAsync(s =>
    {
      s.Post.Url("/api/games?gameId=5");   // nothing the caller sends picks the code
      s.StatusCodeShouldBeOk();
    });

    var gameId = (await result.ReadAsJsonAsync<CreateGameResponse>())!.GameId;

    gameId.Should().BeInRange(100_000, 999_999, "the server draws the code");
    (await EventsOf(gameId)).Should().Equal(new V1.GameCreated(new GameId(gameId)));
    (await SnapshotOf(gameId))!.Players.Should().BeEmpty();
  }

  [Fact]
  public async Task Cascade_GameChanged_through_the_outbox()
  {
    var (result, tracked) = await TrackScenarioAsync(s => s.Post.Url("/api/games"));

    var gameId = (await result.ReadAsJsonAsync<CreateGameResponse>())!.GameId;
    tracked.SingleGameChanged().Should().Be(new GameChanged(gameId));
  }
}
