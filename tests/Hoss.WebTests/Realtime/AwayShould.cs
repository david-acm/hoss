using Hoss.Domain;
using Hoss.Features.JoinGame;
using Hoss.Features.LeaveGame;
using Hoss.Features.ReplaceWithBot;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Realtime;

/// <summary>
/// A player who closed or minimized the game for too long has left it (docs/away.md), through the real hub, clock aside: what the
/// store then holds is what the Leave game button would have left there, and the table is told. When the count runs is
/// <c>AwaySeatsShould</c>'s.
/// </summary>
public class AwayShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private static readonly TimeSpan Limit = TimeSpan.FromSeconds(AwayTime.Default);

  [Fact]
  public async Task Leave_the_game_for_a_player_who_minimized_it_and_tell_the_table()
  {
    var (gameId, ann, _, _, dee) = await DealtTableAsync();
    await using var annPage = await OpenAsync(gameId, ann);
    await using var deePage = await OpenAsync(gameId, dee);
    var pushes = Hub.Pushes.Count;

    (await SayAsync(deePage, gameId, dee, shown: false)).Should().Be(PageShownOutcome.Noted);
    AwayClock.Advance(Limit);

    await LeftAsync(gameId, dee.Seat);
    (await EventsOf(gameId)).OfType<V1.PlayerLeft>().Should().Equal(new V1.PlayerLeft(new PlayerId(dee.PlayerId), new Seat(dee.Seat)));
    (await SnapshotOf(gameId))!.Players.Where(p => p.Left).Should().ContainSingle().Which.Waiting.Should().BeTrue("a bot can take the seat, or its player come back");
    await EventuallyAsync(() => Hub.Pushes.Count > pushes, "the table is told");
  }

  [Fact]
  public async Task Leave_the_game_for_a_player_who_closed_it_and_give_the_seat_back_when_they_open_it_again()
  {
    var (gameId, _, _, _, dee) = await DealtTableAsync();
    var page = await OpenAsync(gameId, dee);
    await page.DisposeAsync();
    await TimePassesUntilLeftAsync(gameId, dee.Seat);

    await using var again = await OpenAsync(gameId, dee);

    await EventuallyAsync(() => Logs.For<AwayLeaver>().Count(e => Equals(e.Properties.GetValueOrDefault("GameId"), gameId)) == 2, "left, and back");
    (await SnapshotOf(gameId))!.Players.Should().OnlyContain(p => p.IsPerson && !p.Left);
    (await EventsOf(gameId)).OfType<V1.PlayerReturned>().Should().Equal(new V1.PlayerReturned(new PlayerId(dee.PlayerId), new Seat(dee.Seat)));
  }

  [Fact]
  public async Task Leave_the_seat_to_the_bot_that_took_it_until_its_player_asks_for_it()
  {
    var (gameId, ann, _, _, dee) = await DealtTableAsync();
    await using var page = await OpenAsync(gameId, dee);
    await SayAsync(page, gameId, dee, shown: false);
    AwayClock.Advance(Limit);
    await LeftAsync(gameId, dee.Seat);
    await Host.Scenario(s =>
    {
      s.Post.Json(new ReplaceWithBotRequest(dee.Seat, BotLevel.Easy)).ToUrl($"/api/games/{gameId}/players/{ann.PlayerId}/replace-with-bot");
      s.StatusCodeShouldBeOk();
    });

    await SayAsync(page, gameId, dee, shown: true);

    (await EventsOf(gameId)).OfType<V1.PlayerReturned>().Should().BeEmpty();
    (await SnapshotOf(gameId))!.Player(new PlayerId(dee.PlayerId))!.Bot.Should().NotBeNull();
  }

  [Fact]
  public async Task Leave_a_player_who_tapped_Leave_game_out_of_it_until_they_ask_to_come_back()
  {
    var (gameId, _, _, _, dee) = await DealtTableAsync();
    await using var page = await OpenAsync(gameId, dee);
    await Host.Scenario(s =>
    {
      s.Post.Url($"/api/games/{gameId}/players/{dee.PlayerId}/leave");
      s.StatusCodeShouldBeOk();
    });

    await SayAsync(page, gameId, dee, shown: false);
    AwayClock.Advance(Limit);
    await SayAsync(page, gameId, dee, shown: true);

    (await SnapshotOf(gameId))!.Player(new PlayerId(dee.PlayerId))!.Left.Should().BeTrue();
    (await EventsOf(gameId)).OfType<V1.PlayerLeft>().Should().ContainSingle();
  }

  [Fact]
  public async Task Keep_the_seat_of_a_player_who_is_back_in_time()
  {
    var (gameId, ann, _, _, dee) = await DealtTableAsync();
    await using var annPage = await OpenAsync(gameId, ann);
    await using var deePage = await OpenAsync(gameId, dee);
    await SayAsync(annPage, gameId, ann, shown: false);
    await SayAsync(deePage, gameId, dee, shown: false);

    await SayAsync(annPage, gameId, ann, shown: true);
    AwayClock.Advance(Limit);
    await LeftAsync(gameId, dee.Seat);   // Dee stayed away, so the time was up for Ann too

    (await EventsOf(gameId)).OfType<V1.PlayerLeft>().Should().ContainSingle().Which.Seat.Number.Should().Be(dee.Seat);
  }

  [Fact]
  public async Task Keep_a_seat_in_the_lobby_and_leave_it_once_the_game_has_started_without_its_player()
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);
    await using var page = await OpenAsync(gameId, ann);
    await SayAsync(page, gameId, ann, shown: false);   // off to send the invite
    AwayClock.Advance(Limit);

    var table = new List<JoinGameResponse> { ann };
    foreach (var (name, team) in new[] { ("Bob", Team.EastWest), ("Cid", Team.NorthSouth), ("Dee", Team.EastWest) })
      table.Add(await Host.JoinAsync(gameId, name, team));
    foreach (var player in table)   // Ann too: she had said she was ready before she went
      await Host.Scenario(s =>
      {
        s.Post.Url($"/api/games/{gameId}/players/{player.PlayerId}/ready");
        s.StatusCodeShouldBeOk();
      });
    (await SnapshotOf(gameId))!.Stage.Should().Be(GameStage.ReadyToDeal);
    await TimePassesUntilLeftAsync(gameId, ann.Seat);
  }

  [Fact]
  public async Task Not_let_one_player_speak_for_anothers_seat()
  {
    var (gameId, ann, _, _, dee) = await DealtTableAsync();
    await using var page = await OpenAsync(gameId, ann);

    (await page.InvokeAsync<PageShownOutcome>(PageShown.Method, gameId, dee.PlayerId, ann.SeatToken, false)).Should().Be(PageShownOutcome.SeatTokenRequired);
    (await page.InvokeAsync<PageShownOutcome>(PageShown.Method, gameId, dee.PlayerId, null, false)).Should().Be(PageShownOutcome.SeatTokenRequired);
    (await page.InvokeAsync<PageShownOutcome>(PageShown.Method, gameId, 9, dee.SeatToken, false)).Should().Be(PageShownOutcome.NotSeated);
  }

  private async Task<(int GameId, JoinGameResponse Ann, JoinGameResponse Bob, JoinGameResponse Cid, JoinGameResponse Dee)> DealtTableAsync()
  {
    var table = await Host.ReadyTableAsync();
    await Host.DealAsync(table.GameId, table.Bob.PlayerId);
    return table;
  }

  private async Task<HubConnection> OpenAsync(int gameId, JoinGameResponse player)
  {
    var connection = new HubConnectionBuilder()
      .WithUrl(new Uri(Host.Server.BaseAddress, "hubs/game"), options =>
      {
        options.HttpMessageHandlerFactory = _ => Host.Server.CreateHandler();
        options.Transports = HttpTransportType.LongPolling;
      })
      .Build();
    await connection.StartAsync();
    await SayAsync(connection, gameId, player, shown: true);
    return connection;
  }

  private static Task<PageShownOutcome> SayAsync(HubConnection page, int gameId, JoinGameResponse player, bool shown) =>
    page.InvokeAsync<PageShownOutcome>(PageShown.Method, gameId, player.PlayerId, player.SeatToken, shown);

  /// <summary>Waits for the line written once the leaving is stored.</summary>
  private async Task LeftAsync(int gameId, int seat) =>
    (await Logs.WaitForAsync(e => e.Category == typeof(AwayLeaver).FullName && Equals(e.Properties.GetValueOrDefault("GameId"), gameId)
      && Equals(e.Properties.GetValueOrDefault("Seat"), seat), TimeSpan.FromSeconds(10))).Should().ContainSingle($"seat {seat} was left");

  /// <summary>As <see cref="LeftAsync"/>, for a count that begins once the server has heard of something: the clock goes on until then.</summary>
  private async Task TimePassesUntilLeftAsync(int gameId, int seat)
  {
    await EventuallyAsync(() =>
    {
      AwayClock.Advance(Limit);
      return Logs.For<AwayLeaver>().Any(e => Equals(e.Properties.GetValueOrDefault("GameId"), gameId));
    }, $"seat {seat} is left in the end");
    await LeftAsync(gameId, seat);
  }

  private static async Task EventuallyAsync(Func<bool> done, string because)
  {
    using var window = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    while (!done())
    {
      window.IsCancellationRequested.Should().BeFalse(because);
      await Task.Delay(20);
    }
  }
}
