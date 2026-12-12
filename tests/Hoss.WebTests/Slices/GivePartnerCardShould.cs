using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.GivePartnerCard;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

// Cid (seat 2) hossed with Hearts trump and asked Ann (seat 0), who sits out, for her best card.
public class GivePartnerCardShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Move_the_card_to_the_lone_player_who_discards_next()
  {
    var table = await Host.CidHossesHeartsAsync();
    await Host.AskPartnerCardAsync(table.GameId, table.Cid.PlayerId, PartnerCardRequest.BestCard);
    var card = (await SnapshotOf(table.GameId))!.Hands[new Seat(0)][0];

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new { card = card.ToString() }).ToUrl($"/api/games/{table.GameId}/players/{table.Ann.PlayerId}/given-card");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<GivePartnerCardResponse>()).Should().Be(new GivePartnerCardResponse(
      table.GameId, table.Ann.PlayerId, card, GameStage.Exchanging, CurrentSeat: 2));
    (await EventsOf(table.GameId)).Last().Should().Be(new V1.PartnerCardGiven(new PlayerId(table.Ann.PlayerId), card));

    var snapshot = (await SnapshotOf(table.GameId))!;
    snapshot.Hands[new Seat(2)].Should().HaveCount(7).And.Contain(card);
    snapshot.Hands[new Seat(0)].Should().HaveCount(5).And.NotContain(card);
    snapshot.ReceivedCard.Should().Be(card);
    tracked.Executed.SingleMessage<GameChanged>().Should().Be(new GameChanged(table.GameId));
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_for_a_card_the_partner_does_not_hold()
  {
    var table = await Host.CidHossesHeartsAsync();
    await Host.AskPartnerCardAsync(table.GameId, table.Cid.PlayerId, PartnerCardRequest.BestCard);
    var notAnns = (await SnapshotOf(table.GameId))!.Hands[new Seat(1)][0];
    var before = (await EventsOf(table.GameId)).Count;

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new GiveCardBody(notAnns)).ToUrl($"/api/games/{table.GameId}/players/{table.Ann.PlayerId}/given-card");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(CardNotInHand));
    (await EventsOf(table.GameId)).Should().HaveCount(before);
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }
}
