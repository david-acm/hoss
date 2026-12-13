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
      [new PlayerView(1, "Ann", Team.EastWest, 1, false, Cards: 0), new PlayerView(2, "Bob", Team.NorthSouth, 0, false, Cards: 0)],
      EveryoneReady: false,
      Hand: []) { Version = 3 });
  }

  [Fact]
  public async Task Carry_the_snapshot_version()
  {
    var gameId = await Host.CreateGameAsync();
    await Host.JoinAsync(gameId, "Ann", Team.EastWest);
    await Host.JoinAsync(gameId, "Bob", Team.NorthSouth);

    var game = (await Host.GetAsJson<GameResponse>($"/api/games/{gameId}"))!;

    game.Version.Should().Be(3).And.Be((await SnapshotOf(gameId))!.Version);
  }

  [Fact]
  public async Task Take_the_viewer_from_the_query_string()
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.EastWest);

    var result = await Host.Scenario(s => s.Get.Url($"/api/games/{gameId}?playerId={ann.PlayerId}"));

    var view = (await result.ReadAsJsonAsync<GameResponse>())!;
    view.Hand.Should().BeEmpty();   // nothing dealt yet; GameViewShould covers the redaction itself
    view.Players.Should().ContainSingle().Which.Cards.Should().Be(0);
  }

  [Fact]
  public async Task Show_a_player_only_their_own_dealt_cards_and_the_bidding()
  {
    var table = await Host.ReadyTableAsync();
    await Host.DealAsync(table.GameId, table.Bob.PlayerId);
    await Host.BidAsync(table.GameId, table.Cid.PlayerId, Bid.Two);
    var hands = (await SnapshotOf(table.GameId))!.Hands;

    var result = await Host.Scenario(s => s.Get.Url($"/api/games/{table.GameId}?playerId={table.Dee.PlayerId}"));

    var game = (await result.ReadAsJsonAsync<GameResponse>())!;
    game.Hand.Should().HaveCount(6).And.Equal(hands[new Seat(3)]);
    game.Players.Select(p => p.Cards).Should().Equal(6, 6, 6, 6);
    game.Stage.Should().Be(GameStage.Bidding);
    game.HandNumber.Should().Be(1);
    game.Dealer.Should().Be(1);
    game.CurrentSeat.Should().Be(3);
    game.Bids.Should().Equal(new BidView(table.Cid.PlayerId, 2, Bid.Two));
    game.WinningBid.Should().BeNull();
    game.Scores.Should().Be(new ScoresView(0, 0));
  }

  [Fact]
  public async Task Return_the_hand_by_hand_history()
  {
    var gameId = await Host.SeedGameAsync(424242, Seeded.FirstHandSet);

    var game = (await Host.GetAsJson<GameResponse>($"/api/games/{gameId}"))!;

    game.History.Should().Equal(new HandHistoryView(1, Dealer: 1, Bidder: 2, Team.NorthSouth, Bid.One, BidderTricks: 0,
      NorthSouthPoints: -1, EastWestPoints: 0, Totals: new ScoresView(-1, 0)));
    (await SnapshotOf(gameId))!.History.Should().ContainSingle().Which.WinningBid.PlayerId.Should().Be(Seeded.Cid);
  }

  [Fact]
  public async Task Answer_404_for_an_unknown_game() =>
    await Host.Scenario(s =>
    {
      s.Get.Url("/api/games/1");
      s.StatusCodeShouldBe(404);
    });
}
