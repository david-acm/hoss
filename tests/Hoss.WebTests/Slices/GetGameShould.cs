using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.WebTests.Harness;

namespace Hoss.WebTests.Slices;

public class GetGameShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Return_the_lobby_from_the_snapshot()
  {
    var gameId = await Host.CreateGameAsync();
    await Host.JoinAsync(gameId, "Ann", Team.EastWest);
    await Host.JoinAsync(gameId, "Bob", Team.NorthSouth);

    var result = await Host.Scenario(s => s.Get.Url($"/api/games/{gameId}"));

    (await result.ReadAsJsonAsync<GameResponse>()).Should().BeEquivalentTo(new GameResponse(
      gameId,
      [new PlayerView(1, "Ann", Team.EastWest, 1, false), new PlayerView(2, "Bob", Team.NorthSouth, 0, false)],
      EveryoneReady: false));
  }

  [Fact]
  public async Task Return_the_hand_and_the_bids_once_dealt()
  {
    var table = await Host.ReadyTableAsync();
    await Host.DealAsync(table.GameId, table.Bob.PlayerId);
    await Host.BidAsync(table.GameId, table.Cid.PlayerId, Bid.Two);
    var hands = (await SnapshotOf(table.GameId))!.Hands;

    var result = await Host.Scenario(s => s.Get.Url($"/api/games/{table.GameId}"));

    var game = (await result.ReadAsJsonAsync<GameResponse>())!;
    game.Stage.Should().Be(GameStage.Bidding);
    game.HandNumber.Should().Be(1);
    game.Dealer.Should().Be(1);
    game.CurrentSeat.Should().Be(3);
    game.Hands.Should().BeEquivalentTo(
      hands.Select(h => new HandView(h.Seat.Number + 1, h.Seat.Number, h.Cards)), o => o.WithStrictOrdering());
    game.Bids.Should().Equal(new BidView(table.Cid.PlayerId, 2, Bid.Two));
    game.WinningBid.Should().BeNull();
    game.Scores.Should().Be(new ScoresView(0, 0));
  }

  [Fact]
  public async Task Answer_404_for_an_unknown_game() =>
    await Host.Scenario(s =>
    {
      s.Get.Url("/api/games/1");
      s.StatusCodeShouldBe(404);
    });
}
