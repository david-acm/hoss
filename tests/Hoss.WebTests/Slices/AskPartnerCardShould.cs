using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.AskPartnerCard;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

// Cid (seat 2) hossed with Hearts trump; his partner Ann (seat 0) sits out.
public class AskPartnerCardShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Ask_the_partner_for_their_best_of_a_suit_discarding_in_the_same_move_and_hand_them_the_turn()
  {
    var table = await Host.CidHossesHeartsAsync();
    var discard = (await SnapshotOf(table.GameId))!.Hands[new Seat(2)][0];

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new { request = "BestOf", suit = "Hearts", discard = discard.ToString() }).ToUrl($"/api/games/{table.GameId}/players/{table.Cid.PlayerId}/partner-card");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<AskPartnerCardResponse>()).Should().Be(new AskPartnerCardResponse(
      table.GameId, table.Cid.PlayerId, PartnerCardRequest.BestOf, Suit.Hearts, GameStage.Exchanging, CurrentSeat: 0));
    (await EventsOf(table.GameId)).TakeLast(2).Should().Equal(
      new V1.PartnerCardAsked(new PlayerId(table.Cid.PlayerId), PartnerCardRequest.BestOf, Suit.Hearts),
      new V1.CardDiscarded(new PlayerId(table.Cid.PlayerId), discard));

    var snapshot = (await SnapshotOf(table.GameId))!;
    snapshot.Hands[new Seat(2)].Should().HaveCount(5).And.NotContain(discard);
    snapshot.PartnerAsk.Should().Be(new PartnerAsk(PartnerCardRequest.BestOf, Suit.Hearts));
    snapshot.CurrentSeat.Should().Be(new Seat(0));
    tracked.Executed.SingleMessage<GameChanged>().Should().Be(new GameChanged(table.GameId));
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_when_asking_for_a_card_without_a_discard()
  {
    var table = await Host.CidHossesHeartsAsync();
    var before = (await EventsOf(table.GameId)).Count;

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new PartnerCardBody(PartnerCardRequest.BestCard)).ToUrl($"/api/games/{table.GameId}/players/{table.Cid.PlayerId}/partner-card");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(DiscardRequired));
    (await EventsOf(table.GameId)).Should().HaveCount(before);
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }
}
