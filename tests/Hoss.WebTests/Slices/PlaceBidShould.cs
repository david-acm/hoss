using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.Bots;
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
    tracked.SingleGameChanged().Should().Be(new GameChanged(table.GameId));
  }

  [Fact]
  public async Task Send_the_last_player_to_call_a_Double_Hoss_alone_even_one_who_already_bid()
  {
    var table = await Host.ReadyTableAsync();
    await Host.DealAsync(table.GameId, table.Bob.PlayerId);
    await Host.BidAsync(table.GameId, table.Cid.PlayerId, Bid.Pass);
    await Host.BidAsync(table.GameId, table.Dee.PlayerId, Bid.Two);
    await Host.BidAsync(table.GameId, table.Ann.PlayerId, Bid.Hoss);
    await Host.BidAsync(table.GameId, table.Bob.PlayerId, Bid.DoubleHoss);
    await Host.BidAsync(table.GameId, table.Cid.PlayerId, Bid.DoubleHoss);

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new BidRequest(Bid.DoubleHoss)).ToUrl($"/api/games/{table.GameId}/players/{table.Dee.PlayerId}/bids");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<PlaceBidResponse>()).Should().Be(new PlaceBidResponse(
      table.GameId, table.Dee.PlayerId, Bid.DoubleHoss, GameStage.SelectingTrump, CurrentSeat: 3,
      WinnerPlayerId: table.Dee.PlayerId, WinningBid: Bid.DoubleHoss));
    (await EventsOf(table.GameId)).TakeLast(3).Should().Equal(
      new V1.BidPlaced(new PlayerId(table.Dee.PlayerId), Bid.DoubleHoss),
      new V1.BiddingWon(new PlayerId(table.Dee.PlayerId), Bid.DoubleHoss),
      new V1.PlayingAlone(new PlayerId(table.Dee.PlayerId), new Seat(1)));

    var snapshot = (await SnapshotOf(table.GameId))!;
    snapshot.LoneSeat.Should().Be(new Seat(3));
    snapshot.SittingOut.Should().Be(new Seat(1));
    tracked.SingleGameChanged().Should().Be(new GameChanged(table.GameId));
  }

  /// <summary>
  /// Rule 5's time limit: nobody answers Cid's Hoss but Bob, so Dee and Ann pass when the time is up and Bob goes alone. It is
  /// set on the running host, and the Hoss keeps the time it was called with: a change meanwhile is for the next one.
  /// </summary>
  [Fact]
  public async Task Pass_for_everyone_who_has_not_answered_a_Hoss_in_time()
  {
    LimitHossAnswers(1);
    var table = await Host.ReadyTableAsync();
    await Host.DealAsync(table.GameId, table.Bob.PlayerId);

    var tracked = await TrackAsync(async () =>
    {
      // Not BidAsync, which would wait for the Hoss's time to run out before Bob answers.
      await Host.Scenario(s => s.Post.Json(new BidRequest(Bid.Hoss)).ToUrl($"/api/games/{table.GameId}/players/{table.Cid.PlayerId}/bids"));
      LimitHossAnswers(30);
      await Host.Scenario(s => s.Post.Json(new BidRequest(Bid.DoubleHoss)).ToUrl($"/api/games/{table.GameId}/players/{table.Bob.PlayerId}/bids"));
    });

    tracked.Executed.MessagesOf<BotTurn>().Should().NotBeEmpty();
    (await EventsOf(table.GameId)).TakeLast(6).Should().Equal(
      new V1.BidPlaced(new PlayerId(table.Cid.PlayerId), Bid.Hoss) { AnswerSeconds = 1 },
      new V1.BidPlaced(new PlayerId(table.Bob.PlayerId), Bid.DoubleHoss),
      new V1.BidPlaced(new PlayerId(table.Dee.PlayerId), Bid.Pass),
      new V1.BidPlaced(new PlayerId(table.Ann.PlayerId), Bid.Pass),
      new V1.BiddingWon(new PlayerId(table.Bob.PlayerId), Bid.DoubleHoss),
      new V1.PlayingAlone(new PlayerId(table.Bob.PlayerId), new Seat(3)));

    // The time runs from the Hoss: Bob's answer does not start it again, and it is never cut short.
    var times = await TimesOf(table.GameId);
    (times[^1] - times[^6]).Should().BeGreaterThan(TimeSpan.FromMilliseconds(1450)).And.BeLessThan(TimeSpan.FromSeconds(20));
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
