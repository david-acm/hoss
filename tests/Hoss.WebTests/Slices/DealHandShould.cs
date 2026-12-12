using Hoss.Domain;
using Hoss.Features.DealHand;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

public class DealHandShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Deal_six_cards_to_each_seat_and_open_the_bidding()
  {
    var table = await Host.ReadyTableAsync();

    var (result, _) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new DealHand(new PlayerId(table.Bob.PlayerId))).ToUrl($"/api/games/{table.GameId}/hands");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<DealHandResponse>()).Should()
      .Be(new DealHandResponse(table.GameId, HandNumber: 1, Dealer: 1, CurrentSeat: 2));

    var dealt = (await EventsOf(table.GameId)).Last().Should().BeOfType<V1.HandDealt>().Subject;
    dealt.Dealer.Should().Be(new Seat(1));
    dealt.Hands.Should().AllSatisfy(h => h.Cards.Should().HaveCount(6));
    dealt.Hands.SelectMany(h => h.Cards).Should().BeEquivalentTo(Deck.All);

    var snapshot = (await SnapshotOf(table.GameId))!;
    snapshot.Stage.Should().Be(GameStage.Bidding);
    snapshot.CurrentSeat.Should().Be(new Seat(2));
    snapshot.Hands.Should().BeEquivalentTo(dealt.Hands, o => o.WithStrictOrdering());
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_when_someone_else_deals()
  {
    var table = await Host.ReadyTableAsync();
    var before = (await EventsOf(table.GameId)).Count;

    var (result, _) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new DealHand(new PlayerId(table.Ann.PlayerId))).ToUrl($"/api/games/{table.GameId}/hands");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(NotDealer));
    (await EventsOf(table.GameId)).Should().HaveCount(before);
  }
}
