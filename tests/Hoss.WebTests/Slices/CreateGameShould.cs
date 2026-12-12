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
      s.Post.Url("/api/games");
      s.StatusCodeShouldBeOk();
    });

    var gameId = (await result.ReadAsJsonAsync<CreateGameResponse>())!.GameId;

    (await EventsOf(gameId)).Should().Equal(new V1.GameCreated(new GameId(gameId)));
    (await SnapshotOf(gameId))!.Players.Should().BeEmpty();
  }

  [Fact]
  public async Task Cascade_GameChanged_through_the_outbox()
  {
    var (result, tracked) = await TrackScenarioAsync(s => s.Post.Url("/api/games"));

    var gameId = (await result.ReadAsJsonAsync<CreateGameResponse>())!.GameId;
    tracked.Executed.SingleMessage<GameChanged>().Should().Be(new GameChanged(gameId));
  }
}
