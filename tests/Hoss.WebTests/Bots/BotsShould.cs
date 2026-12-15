using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.Bots;
using Hoss.Features.ReplaceWithBot;
using Hoss.WebTests.Harness;
using Wolverine;
using Wolverine.Tracking;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Bots;

public class BotsShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Theory]
  [InlineData(BotLevel.Easy)]
  [InlineData(BotLevel.Hard)]
  public async Task Deal_and_play_through_to_the_human_once_the_human_readies(BotLevel level)
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);
    foreach (var team in new[] { Team.EastWest, Team.NorthSouth, Team.EastWest })
      await Host.AddBotAsync(gameId, ann.PlayerId, team, level);

    // Readying up cascades GameChanged -> BotTurn -> GameChanged ... until it is Ann's move.
    var tracked = await Host.TrackActivity(TimeSpan.FromSeconds(60)).ExecuteAndWaitAsync((IMessageContext _) =>
      Host.Scenario(s =>
      {
        s.Post.Url($"/api/games/{gameId}/players/{ann.PlayerId}/ready");
        s.StatusCodeShouldBeOk();
      }));

    var game = (await SnapshotOf(gameId))!;
    game.CurrentSeat.Should().Be(new Seat(ann.Seat), "the bots move until it is the human's turn");
    game.Stage.Should().NotBe(GameStage.ReadyToDeal);

    var events = await EventsOf(gameId);
    var sinceReady = events.SkipWhile(e => e is not V1.PlayerReady).Skip(1).ToList();
    sinceReady.Should().Contain(e => e is V1.HandDealt);
    sinceReady.OfType<V1.BidPlaced>().Should().NotBeEmpty().And.OnlyContain(b => b.PlayerId.Value != ann.PlayerId);
    tracked.Executed.MessagesOf<BotTurn>().Should().NotBeEmpty();
    tracked.Executed.MessagesOf<GameChanged>().Should().HaveCountGreaterThan(1);
  }

  [Fact]
  public async Task Drop_a_turn_the_game_has_moved_past()
  {
    // Ann is ready next to three bots, so the bot in seat 1 deals: the game is at version 6. Seeded straight
    // into the store, so no GameChanged has scheduled anything yet.
    var gameId = await Host.SeedGameAsync(424_242,
    [
      new V1.PlayerJoined(new PlayerId(1), "Ann", Team.NorthSouth, new Seat(0)),
      new V1.BotSeated(new PlayerId(2), "Ada", Team.EastWest, new Seat(1), BotLevel.Easy),
      new V1.BotSeated(new PlayerId(3), "Bix", Team.NorthSouth, new Seat(2), BotLevel.Easy),
      new V1.BotSeated(new PlayerId(4), "Cleo", Team.EastWest, new Seat(3), BotLevel.Easy),
      new V1.PlayerReady(new PlayerId(1)),
    ]);

    var tracked = await Host.TrackActivity().DoNotAssertOnExceptionsDetected()
      .SendMessageAndWaitAsync(new BotTurn(gameId, new Seat(1), Version: 5));

    tracked.Received.MessagesOf<BotTurn>().Should().ContainSingle();
    (await EventsOf(gameId)).Should().HaveCount(6, "a stale turn appends nothing");
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }

  [Fact]
  public async Task Play_for_a_player_who_left_once_a_bot_took_their_seat()
  {
    // Cid (seat 2) bids first and leaves: the table waits. Once Ann gives the seat to a bot, the bot bids for it
    // and play moves on to Dee, a person.
    var (gameId, ann, bob, cid, _) = await Host.ReadyTableAsync();
    await Host.DealAsync(gameId, bob.PlayerId);
    await Host.LeaveAsync(gameId, cid.PlayerId);
    (await SnapshotOf(gameId))!.CurrentSeat.Should().Be(new Seat(2), "nobody moves for a seat that waits");

    await Host.TrackActivity(TimeSpan.FromSeconds(30)).ExecuteAndWaitAsync((IMessageContext _) =>
      Host.Scenario(s =>
      {
        s.Post.Json(new ReplaceWithBotRequest(2, BotLevel.Easy)).ToUrl($"/api/games/{gameId}/players/{ann.PlayerId}/replace-with-bot");
        s.StatusCodeShouldBeOk();
      }));

    var events = await EventsOf(gameId);
    events.SkipWhile(e => e is not V1.BotTookSeat).OfType<V1.BidPlaced>().Should().ContainSingle()
      .Which.PlayerId.Should().Be(new PlayerId(cid.PlayerId));
    (await SnapshotOf(gameId))!.CurrentSeat.Should().Be(new Seat(3));
  }
}
