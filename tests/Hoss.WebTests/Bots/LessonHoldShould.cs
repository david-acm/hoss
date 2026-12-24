using Hoss.Domain;
using Hoss.Features.JoinGame;
using Hoss.Features.Lessons;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Http.Connections;
using Alba;
using Wolverine;
using Wolverine.Tracking;
using Hoss.Ui;
using Hoss.WebTests.Harness.Chaos;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.Extensions.Logging.Abstractions;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Bots;

/// <summary>
/// The lesson hold through the real hub: a learner alone with three bots asks the bots to wait while they read, and the
/// table goes on, from the same turn, when they let go or after a minute at most. A table with another person at it is
/// never held, a hold needs the seat's token, and nothing is stored. The hold's clock is the fixture's
/// <see cref="AppFixture.LessonClock"/>, so "a minute later" is a step of that clock and "the bot is waiting" is its timer.
/// </summary>
public class LessonHoldShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Keep_the_bots_waiting_until_the_learner_lets_go()
  {
    var (gameId, ann) = await AloneWithBotsAsync();
    await using var screen = await ConnectAsync();

    (await screen.HoldAsync(gameId, ann, hold: true)).Should().Be(LessonHoldOutcome.Held);
    var readying = ReadyAsync(gameId, ann);   // the bot in seat 1 is due to deal now
    await WaitForTheHeldBotAsync();

    (await EventsOf(gameId)).Should().NotContain(e => e is V1.HandDealt, "the bots wait while the lesson holds");

    (await screen.HoldAsync(gameId, ann, hold: false)).Should().Be(LessonHoldOutcome.Released);
    await readying;

    var game = (await SnapshotOf(gameId))!;
    (await EventsOf(gameId)).Should().ContainSingle(e => e is V1.HandDealt, "the held turn was played once, not lost and not repeated");
    game.CurrentSeat.Should().Be(new Seat(ann.Seat), "the bots played on to the learner's move");
  }

  [Fact]
  public async Task Let_the_bots_go_on_a_minute_after_a_hold_that_was_never_released()
  {
    var (gameId, ann) = await AloneWithBotsAsync();
    await using var screen = await ConnectAsync();

    await screen.HoldAsync(gameId, ann, hold: true);
    var readying = ReadyAsync(gameId, ann);
    await WaitForTheHeldBotAsync();

    LessonClock.Advance(LessonHold.Longest - TimeSpan.FromSeconds(1));
    (await EventsOf(gameId)).Should().NotContain(e => e is V1.HandDealt, "59 s is still within the hold");
    LessonClock.Advance(TimeSpan.FromSeconds(1));
    await readying;

    (await EventsOf(gameId)).Should().ContainSingle(e => e is V1.HandDealt);
  }

  [Fact]
  public async Task Refuse_a_hold_at_a_table_where_another_person_sits()
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);
    await Host.JoinAsync(gameId, "Bob", Team.EastWest);
    await using var screen = await ConnectAsync();

    (await screen.HoldAsync(gameId, ann, hold: true)).Should().Be(LessonHoldOutcome.NotAlone);
  }

  [Fact]
  public async Task Refuse_a_hold_without_the_seats_token()
  {
    var (gameId, ann) = await AloneWithBotsAsync();
    await using var screen = await ConnectAsync();

    (await screen.HoldAsync(gameId, ann with { SeatToken = "" }, hold: true)).Should().Be(LessonHoldOutcome.SeatTokenRequired);
    (await screen.HoldAsync(gameId, ann with { SeatToken = "not-anns" }, hold: true)).Should().Be(LessonHoldOutcome.SeatTokenRequired);

    await ReadyAsync(gameId, ann);
    (await EventsOf(gameId)).Should().Contain(e => e is V1.HandDealt, "nothing was held: the bots moved at once");
  }

  [Fact]
  public async Task Refuse_a_hold_for_a_seat_that_is_not_a_person_at_the_table()
  {
    var (gameId, ann) = await AloneWithBotsAsync();
    await using var screen = await ConnectAsync();

    (await screen.HoldAsync(gameId, ann with { PlayerId = 2 }, hold: true)).Should().Be(LessonHoldOutcome.NotSeated, "player 2 is a bot");
    (await screen.HoldAsync(gameId + 1, ann, hold: true)).Should().Be(LessonHoldOutcome.NotSeated, "no such game");
  }

  [Fact]
  public async Task Store_nothing()
  {
    var (gameId, ann) = await AloneWithBotsAsync();
    var events = await EventsOf(gameId);
    Hub.Clear();
    await using var screen = await ConnectAsync();

    await screen.HoldAsync(gameId, ann, hold: true);
    await screen.HoldAsync(gameId, ann, hold: false);

    (await EventsOf(gameId)).Should().HaveCount(events.Count, "a hold is never in the stream");
    Hub.Pushes.Should().BeEmpty("nothing committed, so nothing was pushed");
  }

  /// <summary>Ann on seat 0 with three Easy bots, all ready but Ann: nobody moves until she readies up.</summary>
  private async Task<(int GameId, JoinGameResponse Ann)> AloneWithBotsAsync()
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);
    foreach (var team in new[] { Team.EastWest, Team.NorthSouth, Team.EastWest })
      await Host.AddBotAsync(gameId, ann.PlayerId, team, BotLevel.Easy);
    return (gameId, ann);
  }

  /// <summary>
  /// Ann readies up inside a tracked session: it ends once every bot move it set off has been played. It lasts as long
  /// as the test holds the bots, so it gets a minute rather than the default five seconds.
  /// </summary>
  private Task ReadyAsync(int gameId, JoinGameResponse ann) =>
    Host.TrackActivity(TimeSpan.FromSeconds(60)).ExecuteAndWaitAsync((IMessageContext _) => Host.Scenario(s =>
    {
      s.Post.Url($"/api/games/{gameId}/players/{ann.PlayerId}/ready");
      s.StatusCodeShouldBeOk();
    }));

  /// <summary>The bot driver is waiting on the hold: its timer is set on the hold's clock.</summary>
  private async Task WaitForTheHeldBotAsync()
  {
    using var bound = new CancellationTokenSource(TimeSpan.FromSeconds(30));
    while (!LessonClock.Waiting)
      await Task.Delay(TimeSpan.FromMilliseconds(20), bound.Token);
  }

  /// <summary>The learner's page: the real <see cref="GameHubClient"/>, connected to the test host's hub.</summary>
  private async Task<Screen> ConnectAsync()
  {
    var screen = new Screen(() => Host);
    await screen.ConnectAsync(0);
    return screen;
  }

  private sealed class Screen(Func<IAlbaHost> host) : GameHubClient(new ApiAddress(ChaosIngress.BaseAddress), NullLogger<GameHubClient>.Instance)
  {
    public async Task<LessonHoldOutcome> HoldAsync(int gameId, JoinGameResponse seat, bool hold) =>
      await HoldForLessonAsync(gameId, seat.PlayerId, seat.SeatToken, hold) ?? throw new InvalidOperationException("no live connection");

    protected override void ConfigureConnection(HttpConnectionOptions options)
    {
      options.HttpMessageHandlerFactory = _ => host().Server.CreateHandler();
      options.Transports = HttpTransportType.LongPolling;
    }
  }
}
