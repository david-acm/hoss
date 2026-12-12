using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.ReadyUp;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

public class ReadyUpShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Mark_the_player_ready()
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Url($"/api/games/{gameId}/players/{ann.PlayerId}/ready");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<ReadyUpResponse>()).Should()
      .Be(new ReadyUpResponse(gameId, ann.PlayerId, EveryoneReady: false));
    (await EventsOf(gameId)).Last().Should().Be(new V1.PlayerReady(new PlayerId(ann.PlayerId)));
    (await SnapshotOf(gameId))!.Players.Single().Ready.Should().BeTrue();
    tracked.Executed.SingleMessage<GameChanged>().Should().Be(new GameChanged(gameId));
  }

  [Fact]
  public async Task Report_everyone_ready_when_the_fourth_player_readies_up()
  {
    var gameId = await Host.CreateGameAsync();
    var players = new[]
    {
      await Host.JoinAsync(gameId, "Ann", Team.NorthSouth),
      await Host.JoinAsync(gameId, "Bob", Team.EastWest),
      await Host.JoinAsync(gameId, "Cid", Team.NorthSouth),
      await Host.JoinAsync(gameId, "Dee", Team.EastWest),
    };

    ReadyUpResponse? last = null;
    foreach (var player in players)
    {
      var (result, _) = await TrackScenarioAsync(s => s.Post.Url($"/api/games/{gameId}/players/{player.PlayerId}/ready"));
      last = await result.ReadAsJsonAsync<ReadyUpResponse>();
    }

    last!.EveryoneReady.Should().BeTrue();
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_for_a_player_not_in_the_game()
  {
    var gameId = await Host.CreateGameAsync();

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Url($"/api/games/{gameId}/players/7/ready");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(PlayerNotInGame));
    (await EventsOf(gameId)).Should().ContainSingle();
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }
}
