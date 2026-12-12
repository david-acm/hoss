using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.PlaceBid;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

public class PlaceBidShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Hand_the_bidding_to_the_highest_bidder_after_four_bids()
  {
    var table = await Host.ReadyTableAsync();
    await Host.DealAsync(table.GameId, table.Bob.PlayerId);
    await Host.BidAsync(table.GameId, table.Cid.PlayerId, Bid.Pass);
    await Host.BidAsync(table.GameId, table.Dee.PlayerId, Bid.Three);
    await Host.BidAsync(table.GameId, table.Ann.PlayerId, Bid.Pass);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new { bid = "Pass" }).ToUrl($"/api/games/{table.GameId}/players/{table.Bob.PlayerId}/bids");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<PlaceBidResponse>()).Should().Be(new PlaceBidResponse(
      table.GameId, table.Bob.PlayerId, Bid.Pass, GameStage.SelectingTrump, CurrentSeat: 3,
      WinnerPlayerId: table.Dee.PlayerId, WinningBid: Bid.Three));
    (await EventsOf(table.GameId)).TakeLast(2).Should().Equal(
      new V1.BidPlaced(new PlayerId(table.Bob.PlayerId), Bid.Pass),
      new V1.BiddingWon(new PlayerId(table.Dee.PlayerId), Bid.Three));

    var snapshot = (await SnapshotOf(table.GameId))!;
    snapshot.Stage.Should().Be(GameStage.SelectingTrump);
    snapshot.WinningBid.Should().Be(new PlacedBid(new PlayerId(table.Dee.PlayerId), new Seat(3), Bid.Three));
    tracked.Executed.SingleMessage<GameChanged>().Should().Be(new GameChanged(table.GameId));
  }

  [Fact]
  public async Task Send_the_dealer_alone_with_a_Double_Hoss_over_the_other_teams_Hoss()
  {
    var table = await Host.ReadyTableAsync();
    await Host.DealAsync(table.GameId, table.Bob.PlayerId);
    await Host.BidAsync(table.GameId, table.Cid.PlayerId, Bid.Hoss);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new BidRequest(Bid.DoubleHoss)).ToUrl($"/api/games/{table.GameId}/players/{table.Bob.PlayerId}/bids");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<PlaceBidResponse>()).Should().Be(new PlaceBidResponse(
      table.GameId, table.Bob.PlayerId, Bid.DoubleHoss, GameStage.SelectingTrump, CurrentSeat: 1,
      WinnerPlayerId: table.Bob.PlayerId, WinningBid: Bid.DoubleHoss));
    (await EventsOf(table.GameId)).TakeLast(3).Should().Equal(
      new V1.BidPlaced(new PlayerId(table.Bob.PlayerId), Bid.DoubleHoss),
      new V1.BiddingWon(new PlayerId(table.Bob.PlayerId), Bid.DoubleHoss),
      new V1.PlayingAlone(new PlayerId(table.Bob.PlayerId), new Seat(3)));

    var snapshot = (await SnapshotOf(table.GameId))!;
    snapshot.LoneSeat.Should().Be(new Seat(1));
    snapshot.SittingOut.Should().Be(new Seat(3));
    tracked.Executed.SingleMessage<GameChanged>().Should().Be(new GameChanged(table.GameId));
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_for_a_bid_out_of_turn()
  {
    var table = await Host.ReadyTableAsync();
    await Host.DealAsync(table.GameId, table.Bob.PlayerId);
    var before = (await EventsOf(table.GameId)).Count;

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new BidRequest(Bid.Two)).ToUrl($"/api/games/{table.GameId}/players/{table.Ann.PlayerId}/bids");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(NotYourTurn));
    (await EventsOf(table.GameId)).Should().HaveCount(before);
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }
}
