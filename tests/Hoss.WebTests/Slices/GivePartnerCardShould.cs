using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.GetGame;
using Hoss.Features.GivePartnerCard;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

// Cid (seat 2) hossed with Hearts trump and asked Ann (seat 0), who sits out, for a card, discarding in the same move.
// The ask is only a request: Ann gives any card she holds (rule 8).
public class GivePartnerCardShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private async Task<Card> AskedAndDiscardedAsync(int gameId, int cid, PartnerCardRequest request = PartnerCardRequest.BestCard, Suit? suit = null)
  {
    var discard = (await SnapshotOf(gameId))!.Hands[new Seat(2)][0];
    await Host.AskPartnerCardAsync(gameId, cid, request, suit, discard);
    return discard;
  }

  [Fact]
  public async Task Move_a_card_other_than_the_asked_best_to_the_lone_player_and_open_play_with_the_player_after_the_dealer()
  {
    var table = await Host.CidHossesHeartsAsync();
    var anns = (await SnapshotOf(table.GameId))!.Hands[new Seat(0)];
    var asked = Trumps.EffectiveSuit(anns[0], Suit.Hearts);
    var best = anns.Where(c => Trumps.EffectiveSuit(c, Suit.Hearts) == asked).MaxBy(c => Trumps.Strength(c, Suit.Hearts));
    var card = anns.First(c => c != best);                       // Ann holds the asked suit but keeps her best of it
    var discard = await AskedAndDiscardedAsync(table.GameId, table.Cid.PlayerId, PartnerCardRequest.BestOf, asked);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new { card = card.ToString() }).ToUrl($"/api/games/{table.GameId}/players/{table.Ann.PlayerId}/given-card");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<GivePartnerCardResponse>()).Should().Be(new GivePartnerCardResponse(
      table.GameId, table.Ann.PlayerId, card, GameStage.Playing, CurrentSeat: 2));
    (await EventsOf(table.GameId)).Last().Should().Be(new V1.PartnerCardGiven(new PlayerId(table.Ann.PlayerId), card));

    var snapshot = (await SnapshotOf(table.GameId))!;
    snapshot.Stage.Should().Be(GameStage.Playing);
    snapshot.Hands[new Seat(2)].Should().HaveCount(6).And.Contain(card).And.NotContain(discard);
    snapshot.Hands[new Seat(0)].Should().HaveCount(5).And.NotContain(card);
    snapshot.ReceivedCard.Should().Be(card);
    tracked.Executed.SingleMessage<GameChanged>().Should().Be(new GameChanged(table.GameId));

    var lone = (await Host.GetAsJson<GameResponse>($"/api/games/{table.GameId}?playerId={table.Cid.PlayerId}"))!;
    lone.Hand.Should().BeEquivalentTo(snapshot.Hands[new Seat(2)]);
    lone.ReceivedCard.Should().Be(card);
    (await Host.GetAsJson<GameResponse>($"/api/games/{table.GameId}?playerId={table.Bob.PlayerId}"))!.ReceivedCard.Should().BeNull();
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_for_a_card_the_partner_does_not_hold()
  {
    var table = await Host.CidHossesHeartsAsync();
    await AskedAndDiscardedAsync(table.GameId, table.Cid.PlayerId);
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
