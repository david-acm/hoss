using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.JoinGame;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

public class JoinGameShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Seat_the_player_and_append_PlayerJoinedV2_with_the_hash_of_the_seat_token_it_returns()
  {
    var gameId = await Host.CreateGameAsync();
    await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new JoinGame("Bob", Team.NorthSouth)).ToUrl($"/api/games/{gameId}/players");
      s.StatusCodeShouldBeOk();
    });

    var joined = (await result.ReadAsJsonAsync<JoinGameResponse>())!;
    joined.Should().Be(new JoinGameResponse(gameId, PlayerId: 2, Team.NorthSouth, Seat: 2, joined.SeatToken));
    joined.SeatToken.Should().MatchRegex("^[A-Za-z0-9_-]{22}$");
    (await EventsOf(gameId)).Last().Should()
      .Be(new V2.PlayerJoinedV2(new PlayerId(2), "Bob", Team.NorthSouth, new Seat(2), SeatToken.Hash(joined.SeatToken)));
    (await SnapshotOf(gameId))!.Version.Should().Be(3);
    tracked.SingleGameChanged().Should().Be(new GameChanged(gameId));
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_when_the_team_is_full()
  {
    var gameId = await Host.CreateGameAsync();
    await Host.JoinAsync(gameId, "Ann", Team.EastWest);
    await Host.JoinAsync(gameId, "Bob", Team.EastWest);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new JoinGame("Cid", Team.EastWest)).ToUrl($"/api/games/{gameId}/players");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(TeamFull));
    (await EventsOf(gameId)).Should().HaveCount(3);
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }

  [Theory]
  [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", nameof(PlayerNameTooLong))]
  [InlineData("b1tch", nameof(PlayerNameNotAllowed))]
  public async Task Answer_400_with_the_name_rule_and_append_nothing_for_a_name_the_rules_turn_down(string name, string title)
  {
    var gameId = await Host.CreateGameAsync();

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new JoinGame(name, Team.EastWest)).ToUrl($"/api/games/{gameId}/players");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    var problem = (await result.ReadAsJsonAsync<ProblemDetails>())!;
    problem.Title.Should().Be(title);
    problem.Detail.Should().NotContain(name);
    (await EventsOf(gameId)).Should().HaveCount(1);
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }

  [Fact]
  public async Task Answer_404_for_an_unknown_game() =>
    await Host.Scenario(s =>
    {
      s.Post.Json(new JoinGame("Ann", Team.EastWest)).ToUrl("/api/games/1/players");
      s.StatusCodeShouldBe(404);
    });
}
