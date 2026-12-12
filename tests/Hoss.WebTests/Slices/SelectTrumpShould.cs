using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.SelectTrump;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

public class SelectTrumpShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Name_trump_and_open_play_with_the_player_after_the_dealer()
  {
    var table = await Host.BiddingWonByCidAsync();

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new { suit = "Hearts" }).ToUrl($"/api/games/{table.GameId}/players/{table.Cid.PlayerId}/trump");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<SelectTrumpResponse>()).Should().Be(new SelectTrumpResponse(
      table.GameId, table.Cid.PlayerId, Suit.Hearts, GameStage.Playing, CurrentSeat: 2));
    (await EventsOf(table.GameId)).Last().Should().Be(new V1.TrumpSelected(new PlayerId(table.Cid.PlayerId), Suit.Hearts));

    var snapshot = (await SnapshotOf(table.GameId))!;
    snapshot.Stage.Should().Be(GameStage.Playing);
    snapshot.Trump.Should().Be(Suit.Hearts);
    snapshot.TrickLeader.Should().Be(new Seat(2));
    tracked.Executed.SingleMessage<GameChanged>().Should().Be(new GameChanged(table.GameId));
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_when_someone_else_names_trump()
  {
    var table = await Host.BiddingWonByCidAsync();
    var before = (await EventsOf(table.GameId)).Count;

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new TrumpRequest(Suit.Hearts)).ToUrl($"/api/games/{table.GameId}/players/{table.Dee.PlayerId}/trump");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(NotYourTurn));
    (await EventsOf(table.GameId)).Should().HaveCount(before);
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }
}
