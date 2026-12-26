using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Features.Rematch;
using Hoss.WebTests.Harness;
using static Hoss.Domain.HossEvents;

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
  public async Task Give_the_seat_on_its_bid_its_legal_bids_and_the_push_none()
  {
    // docs/decisions/0010-server-sends-results.md: the seat's results ride on its own read, never on the public push.
    var table = await Host.ReadyTableAsync();
    await Host.DealAsync(table.GameId, table.Bob.PlayerId);
    Hub.Clear();
    await Host.BidAsync(table.GameId, table.Cid.PlayerId, Bid.Two);

    var dee = (await Host.GetAsJson<GameResponse>($"/api/games/{table.GameId}?playerId={table.Dee.PlayerId}"))!;
    var ann = (await Host.GetAsJson<GameResponse>($"/api/games/{table.GameId}?playerId={table.Ann.PlayerId}"))!;

    dee.LegalBids.Should().Equal(Bid.Pass, Bid.Three, Bid.Four, Bid.Five, Bid.Six, Bid.Hoss);
    ann.LegalBids.Should().BeEmpty("it is Dee's bid");
    var pushed = (GameResponse)Hub.Pushes.Should().ContainSingle().Subject.Args.Single()!;
    pushed.LegalBids.Should().BeEmpty();
    pushed.LegalPlays.Should().BeEmpty();
  }

  [Fact]
  public async Task Tell_a_seat_still_to_play_which_cards_will_follow_and_never_the_push()
  {
    var table = await Host.BiddingWonByCidAsync();
    await Host.SelectTrumpAsync(table.GameId, table.Cid.PlayerId, Suit.Hearts);
    var hands = (await SnapshotOf(table.GameId))!.Hands;
    var card = hands[new Seat(2)][0];
    Hub.Clear();
    await Host.PlayCardAsync(table.GameId, table.Cid.PlayerId, card);   // Cid leads; Dee is next, then Ann

    var ann = (await Host.GetAsJson<GameResponse>($"/api/games/{table.GameId}?playerId={table.Ann.PlayerId}"))!;

    ann.NextPlays.Should().NotBeEmpty().And.Equal(Trumps.LegalPlays(hands[new Seat(0)], card, Suit.Hearts));
    ann.LegalPlays.Should().BeEmpty("it is Dee's move, and the released apps read only these");
    var pushed = (GameResponse)Hub.Pushes.Should().ContainSingle().Subject.Args.Single()!;
    pushed.NextPlays.Should().BeEmpty();
  }

  [Fact]
  public async Task Advise_the_seat_on_its_move_only_when_asked_and_never_in_the_push()
  {
    // docs/decisions/0010-server-sends-results.md, phase 3: Hard's advice rides only on the seat's own read that asks.
    var table = await Host.ReadyTableAsync();
    Hub.Clear();
    await Host.DealAsync(table.GameId, table.Bob.PlayerId);   // Cid bids first

    var asked = (await Host.GetAsJson<GameResponse>($"/api/games/{table.GameId}?playerId={table.Cid.PlayerId}&advice=true"))!;
    var plain = (await Host.GetAsJson<GameResponse>($"/api/games/{table.GameId}?playerId={table.Cid.PlayerId}"))!;
    var notTheirMove = (await Host.GetAsJson<GameResponse>($"/api/games/{table.GameId}?playerId={table.Dee.PlayerId}&advice=true"))!;
    var spectator = (await Host.GetAsJson<GameResponse>($"/api/games/{table.GameId}?advice=true"))!;

    asked.Advice.Should().NotBeNull();
    asked.LegalBids.Should().Contain(asked.Advice!.Bid!.Value);
    asked.Advice.Tricks.Should().BeInRange(0, 6);
    plain.Advice.Should().BeNull("the read did not ask");
    notTheirMove.Advice.Should().BeNull("it is Cid's bid");
    spectator.Advice.Should().BeNull();
    Hub.Pushes.Select(p => ((GameResponse)p.Args.Single()!).Advice).Should().AllSatisfy(a => a.Should().BeNull());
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
  public async Task Show_every_seat_of_the_last_scored_hand_as_dealt_to_any_viewer()
  {
    var gameId = await Host.SeedGameAsync(424243, Seeded.FirstHandSet);
    var dealt = ((V1.HandDealt)Seeded.Dealt.Last()).Hands;

    var seated = (await Host.GetAsJson<GameResponse>($"/api/games/{gameId}?playerId={Seeded.Ann.Value}"))!;
    var anyone = (await Host.GetAsJson<GameResponse>($"/api/games/{gameId}"))!;

    seated.LastDeal.Should().BeEquivalentTo(new DealView(1, Dealer: 1,
      [.. dealt.OrderBy(h => h.Key.Number).Select(h => new SeatCardsView(h.Key.Number, h.Value))]), o => o.WithStrictOrdering());
    anyone.LastDeal.Should().BeEquivalentTo(seated.LastDeal);
  }

  [Fact]
  public async Task Never_show_the_deal_of_the_hand_in_play()
  {
    var gameId = await Host.SeedGameAsync(424244, Seeded.Dealt);

    (await Host.GetAsJson<GameResponse>($"/api/games/{gameId}?playerId={Seeded.Ann.Value}"))!.LastDeal.Should().BeNull();
    (await Host.GetAsJson<GameResponse>($"/api/games/{gameId}"))!.LastDeal.Should().BeNull();
  }

  [Fact]
  public async Task Number_a_rematch_in_its_lobby_the_same_for_every_viewer()
  {
    var first = await Host.SeedGameAsync(424245, Seeded.Won);
    var rematch = (await (await Host.Scenario(s =>
    {
      s.Post.Url($"/api/games/{first}/players/{Seeded.Bob.Value}/rematch");
      s.StatusCodeShouldBeOk();
    })).ReadAsJsonAsync<RematchResponse>())!.RematchGameId;

    (await Host.GetAsJson<GameResponse>($"/api/games/{rematch}"))!.Series.Should().Be(new SeriesView(2, NorthSouth: 1, EastWest: 0));
    (await Host.GetAsJson<GameResponse>($"/api/games/{rematch}?playerId={Seeded.Dee.Value}"))!.Series.Should().Be(new SeriesView(2, 1, 0));
    (await Host.GetAsJson<GameResponse>($"/api/games/{first}"))!.Series.Should().BeNull("the first game of the night is no series yet");
  }

  [Fact]
  public async Task Follow_the_whole_chain_of_rematches_and_count_a_finished_game()
  {
    await Host.SeedGameAsync(424246, [.. Seeded.Won, new V1.RematchStarted(new GameId(424247))]);                  // NS
    await Host.SeedGameAsync(424247, [.. Seeded.Dealt, new V1.GameWon(Team.EastWest), new V1.RematchStarted(new GameId(424248))]);
    await Host.SeedGameAsync(424248, [.. Seeded.Dealt, new V1.GameWon(Team.EastWest)]);

    (await Host.GetAsJson<GameResponse>($"/api/games/424248"))!.Series.Should().Be(new SeriesView(3, NorthSouth: 1, EastWest: 2));
    (await Host.GetAsJson<GameResponse>($"/api/games/424247"))!.Series.Should().Be(new SeriesView(2, NorthSouth: 1, EastWest: 1));
  }

  [Fact]
  public async Task Leave_the_series_out_while_the_game_is_played()
  {
    await Host.SeedGameAsync(424249, [.. Seeded.Won, new V1.RematchStarted(new GameId(424250))]);
    await Host.SeedGameAsync(424250, Seeded.Dealt);

    (await Host.GetAsJson<GameResponse>($"/api/games/424250"))!.Series.Should().BeNull();
  }

  [Fact]
  public async Task Answer_404_for_an_unknown_game() =>
    await Host.Scenario(s =>
    {
      s.Get.Url("/api/games/1");
      s.StatusCodeShouldBe(404);
    });
}
