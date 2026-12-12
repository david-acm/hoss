using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.Discard;
using Hoss.Features.GetGame;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

// Cid (seat 2) hossed with Hearts trump, asked Ann (seat 0) for her best card and received it.
public class DiscardShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private async Task<(int GameId, int Cid, int Bob, Card Received)> ReceivedAsync()
  {
    var table = await Host.CidHossesHeartsAsync();
    await Host.AskPartnerCardAsync(table.GameId, table.Cid.PlayerId, PartnerCardRequest.BestCard);
    var card = (await SnapshotOf(table.GameId))!.Hands[new Seat(0)][0];
    await Host.GivePartnerCardAsync(table.GameId, table.Ann.PlayerId, card);
    return (table.GameId, table.Cid.PlayerId, table.Bob.PlayerId, card);
  }

  [Fact]
  public async Task Discard_back_to_six_and_open_play_with_the_player_after_the_dealer()
  {
    var (gameId, cid, _, received) = await ReceivedAsync();
    var discard = (await SnapshotOf(gameId))!.Hands[new Seat(2)].First(c => c != received);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new { card = discard.ToString() }).ToUrl($"/api/games/{gameId}/players/{cid}/discard");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<DiscardResponse>()).Should().Be(new DiscardResponse(gameId, cid, discard, GameStage.Playing, CurrentSeat: 2));
    (await EventsOf(gameId)).Last().Should().Be(new V1.CardDiscarded(new PlayerId(cid), discard));

    var snapshot = (await SnapshotOf(gameId))!;
    snapshot.Stage.Should().Be(GameStage.Playing);
    snapshot.Hands[new Seat(2)].Should().HaveCount(6).And.Contain(received).And.NotContain(discard);
    tracked.Executed.SingleMessage<GameChanged>().Should().Be(new GameChanged(gameId));

    var view = (await Host.GetAsJson<GameResponse>($"/api/games/{gameId}?playerId={cid}"))!;
    view.Hand.Should().BeEquivalentTo(snapshot.Hands[new Seat(2)]);
    view.ReceivedCard.Should().Be(received);
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_for_a_card_the_lone_player_does_not_hold()
  {
    var (gameId, cid, _, _) = await ReceivedAsync();
    var bobs = (await SnapshotOf(gameId))!.Hands[new Seat(1)][0];
    var before = (await EventsOf(gameId)).Count;

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new DiscardBody(bobs)).ToUrl($"/api/games/{gameId}/players/{cid}/discard");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(CardNotInHand));
    (await EventsOf(gameId)).Should().HaveCount(before);
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }
}
