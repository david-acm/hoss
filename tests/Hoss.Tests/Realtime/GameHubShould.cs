using System.Reflection;
using System.Security.Claims;
using Hoss.Domain;
using Hoss.Features.Bots;
using Hoss.Features.LeaveGame;
using Hoss.Features.SummaryReady;
using Hoss.Realtime;
using Hoss.Telemetry;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Tests.Realtime;

public class GameHubShould
{
  [Fact]
  public async Task Add_the_connection_to_the_game_group()
  {
    var groups = new RecordingGroups();
    var hub = new GameHub(null!, new ReactionThrottle(TimeProvider.System), new LessonHolds(TimeProvider.System), new SummaryReadiness(TimeProvider.System), new HubMetrics(), NobodyAway(), new OpenPages()) { Context = new Caller("conn-1"), Groups = groups };

    await hub.JoinGame(4242);

    groups.Added.Should().Equal(("conn-1", "game-4242"));
  }

  [Fact]
  public async Task Count_a_connection_from_connect_until_disconnect()
  {
    using var metrics = new HubMetrics();
    var hub = new GameHub(null!, new ReactionThrottle(TimeProvider.System), new LessonHolds(TimeProvider.System), new SummaryReadiness(TimeProvider.System), metrics, NobodyAway(), new OpenPages()) { Context = new Caller("conn-1") };

    await hub.OnConnectedAsync();
    var open = metrics.Connections;
    await hub.OnDisconnectedAsync(null);

    open.Should().Be(1);
    metrics.Connections.Should().Be(0);
  }

  [Fact]
  public async Task Broadcast_hand_summary_ready_to_the_game_group_once_all_humans_dismiss()
  {
    const string token = "anns-token";
    var cards = Deck.All.ToArray();
    var hands = new Dictionary<Seat, IReadOnlyList<Card>>
    {
      [new Seat(0)] = cards[0..6],
      [new Seat(1)] = cards[6..12],
      [new Seat(2)] = cards[12..18],
      [new Seat(3)] = cards[18..24],
    };
    var game = Lobby.Given(
      Lobby.Created,
      Lobby.JoinedV2(1, "Ann", Team.NorthSouth, 0, SeatToken.Hash(token)),
      new V1.BotSeated(new PlayerId(2), "Ada", Team.EastWest, new Seat(1), BotLevel.Easy),
      new V1.BotSeated(new PlayerId(3), "Bix", Team.NorthSouth, new Seat(2), BotLevel.Easy),
      new V1.BotSeated(new PlayerId(4), "Cleo", Team.EastWest, new Seat(3), BotLevel.Easy),
      new V1.HandDealt(1, new Seat(0), hands),
      new V1.HandScored(Team.NorthSouth, 4, new GameScore(4, 0)));

    var sent = new List<(string Group, string Method, object?[] Args)>();
    var hub = new GameHub(
      StoreReturning(game),
      new ReactionThrottle(TimeProvider.System),
      new LessonHolds(TimeProvider.System),
      new SummaryReadiness(TimeProvider.System), new HubMetrics(), NobodyAway(), new OpenPages())
    {
      Context = new Caller("conn-1"),
      Clients = ClientsRecording(sent),
    };

    var outcome = await hub.DismissHandSummary(game.GameId.Value, 1, token, 1);

    outcome.Should().Be(SummaryDismissOutcome.AllReady);
    sent.Should().ContainSingle(s => s.Group == GameHub.GroupFor(game.GameId.Value)
      && s.Method == SummaryReady.ReadyMethod
      && s.Args.Length == 1
      && Equals(s.Args[0], new SummaryReadyNotice(game.GameId.Value, 1)));
  }

  [Fact]
  public async Task Take_a_seats_word_for_its_page_only_with_the_seats_token()
  {
    var game = Lobby.Given(
      Lobby.Created,
      Lobby.JoinedV2(1, "Ann", Team.NorthSouth, 0, SeatToken.Hash("anns-token")),
      new V1.BotSeated(new PlayerId(2), "Ada", Team.EastWest, new Seat(1), BotLevel.Easy));
    var away = NobodyAway();
    var hub = new GameHub(StoreReturning(game), new ReactionThrottle(TimeProvider.System), new LessonHolds(TimeProvider.System),
      new SummaryReadiness(TimeProvider.System), new HubMetrics(), away, new OpenPages()) { Context = new Caller("conn-1") };

    (await hub.PageShown(4242, 1, null, true)).Should().Be(PageShownOutcome.SeatTokenRequired);
    (await hub.PageShown(4242, 1, "someone-elses", true)).Should().Be(PageShownOutcome.SeatTokenRequired);
    (await hub.PageShown(4242, 2, null, true)).Should().Be(PageShownOutcome.NotSeated, "a bot has no page");
    (await hub.PageShown(4242, 9, "anns-token", true)).Should().Be(PageShownOutcome.NotSeated);
    away.Knows("conn-1", 4242, new PlayerId(1)).Should().BeFalse("nobody spoke for Ann's seat yet");

    (await hub.PageShown(4242, 1, "anns-token", true)).Should().Be(PageShownOutcome.Noted);
    away.Knows("conn-1", 4242, new PlayerId(1)).Should().BeTrue();

    await hub.OnDisconnectedAsync(null);
    away.Knows("conn-1", 4242, new PlayerId(1)).Should().BeFalse("its connection ended");
  }

  [Fact]
  public async Task Not_take_a_page_for_open_whose_connection_ended_while_its_seat_was_looked_up()
  {
    var game = Lobby.Given(Lobby.Created, Lobby.JoinedV2(1, "Ann", Team.NorthSouth, 0, SeatToken.Hash("anns-token")));
    var away = NobodyAway();
    var hub = new GameHub(StoreReturning(game), new ReactionThrottle(TimeProvider.System), new LessonHolds(TimeProvider.System),
      new SummaryReadiness(TimeProvider.System), new HubMetrics(), away, new OpenPages()) { Context = new Caller("conn-1", aborted: new CancellationToken(canceled: true)) };

    await hub.PageShown(4242, 1, "anns-token", true);

    away.Knows("conn-1", 4242, new PlayerId(1)).Should().BeFalse("nothing would ever close it");
  }

  [Fact]
  public async Task Count_a_page_as_there_from_opening_the_game_until_its_connection_ends()
  {
    var pages = new OpenPages();
    var hub = HubFor(pages, new Caller("conn-1"));
    pages.AnyoneThere.Should().BeFalse();

    await hub.JoinGame(4242);
    pages.AnyoneThere.Should().BeTrue("a page that never says whether it is on screen counts: iPhone 1.0.2 doesn't");

    await hub.OnDisconnectedAsync(null);
    pages.AnyoneThere.Should().BeFalse();
  }

  [Fact]
  public async Task Count_a_page_off_the_screen_as_not_there()
  {
    var pages = new OpenPages();
    var hub = HubFor(pages, new Caller("conn-1"));
    await hub.JoinGame(4242);

    await hub.PageShown(4242, 1, null, shown: false);
    pages.AnyoneThere.Should().BeFalse("minimized, or behind another tab");

    await hub.PageShown(4242, 1, null, shown: true);
    pages.AnyoneThere.Should().BeTrue();
  }

  [Fact]
  public async Task Not_count_a_page_whose_connection_ended_as_it_opened_the_game()
  {
    var pages = new OpenPages();
    var hub = HubFor(pages, new Caller("conn-1", aborted: new CancellationToken(canceled: true)));

    await hub.JoinGame(4242);
    await hub.PageShown(4242, 1, null, shown: true);

    pages.AnyoneThere.Should().BeFalse("nothing would ever close it, and the server would never sleep");
  }

  private static GameHub HubFor(OpenPages pages, HubCallerContext caller) =>
    new(StoreReturning(null), new ReactionThrottle(TimeProvider.System), new LessonHolds(TimeProvider.System),
      new SummaryReadiness(TimeProvider.System), new HubMetrics(), NobodyAway(), pages) { Context = caller, Groups = new RecordingGroups() };

  private static AwaySeats NobodyAway() =>
    new(new AwayTime(new ConfigurationBuilder().AddInMemoryCollection().Build(), NullLogger<AwayTime>.Instance), TimeProvider.System,
      (_, _, _) => Task.FromResult(AwayEnd.Over), (_, _, _) => Task.CompletedTask, CancellationToken.None);

  private static IDocumentStore StoreReturning(HossGame? game)
  {
    var session = DispatchProxy.Create<IQuerySession, StubProxy>();
    ((StubProxy)session).Answer = (m, _) => m.Name switch
    {
      nameof(IQuerySession.LoadAsync) => Task.FromResult(game),
      nameof(IAsyncDisposable.DisposeAsync) => ValueTask.CompletedTask,
      _ => null,
    };
    var store = DispatchProxy.Create<IDocumentStore, StubProxy>();
    ((StubProxy)store).Answer = (m, _) => m.Name == nameof(IDocumentStore.QuerySession) ? session : null;
    return store;
  }

  private static IHubCallerClients ClientsRecording(List<(string Group, string Method, object?[] Args)> sent)
  {
    var clients = DispatchProxy.Create<IHubCallerClients, StubProxy>();
    ((StubProxy)clients).Answer = (m, args) =>
    {
      if (m.Name != nameof(IHubCallerClients.Group))
        return null;
      var group = (string)args![0]!;
      var proxy = DispatchProxy.Create<IClientProxy, StubProxy>();
      ((StubProxy)proxy).Answer = (pm, pargs) =>
      {
        if (pm.Name == nameof(IClientProxy.SendCoreAsync))
          sent.Add((group, (string)pargs![0]!, (object?[])pargs[1]!));
        return Task.CompletedTask;
      };
      return proxy;
    };
    return clients;
  }

  private class StubProxy : DispatchProxy
  {
    public Func<MethodInfo, object?[]?, object?> Answer { get; set; } = (_, _) => null;
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Answer(targetMethod!, args);
  }

  private sealed class RecordingGroups : IGroupManager
  {
    public List<(string Connection, string Group)> Added { get; } = [];

    public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
    {
      Added.Add((connectionId, groupName));
      return Task.CompletedTask;
    }

    public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) =>
      throw new NotSupportedException();
  }

  private sealed class Caller(string connectionId, CancellationToken aborted = default) : HubCallerContext
  {
    public override string ConnectionId => connectionId;
    public override string? UserIdentifier => null;
    public override ClaimsPrincipal? User => null;
    public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
    public override IFeatureCollection Features { get; } = new FeatureCollection();
    public override CancellationToken ConnectionAborted => aborted;
    public override void Abort() { }
  }
}
