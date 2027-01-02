using System.Net;
using Hoss.Features.GetGame;
using Hoss.Domain;
using Hoss.Features.LeaveGame;
using Hoss.WebTests.Harness;
using Hoss.WebTests.Harness.Chaos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;
using Wolverine.Tracking;
using Xunit.Abstractions;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Chaos;

/// <summary>
/// Instances, revisions and connections (#97): what a player's circuit sees when its response is lost, its hub
/// connection drops and comes back (within SignalR's reconnect window and after it), the rejoin of the game's group
/// fails, the host is killed mid-command or restarted while a bot is due, two instances serve one game without a
/// backplane, and seat tokens across tabs, a return to the seat and a rematch.
/// </summary>
[Trait("Category", "Chaos")]
public class ConnectionsShould(ChaosAppFixture fixture, ITestOutputHelper output) : ChaosExperiment(fixture)
{
  private const int Seeded = 979_797;

  // --- A lost response (the command was applied once) ---

  [Fact]
  public async Task Show_the_applied_move_and_an_error_when_a_commands_response_is_lost()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    bob.Http.LoseResponse(ClientHttpFaults.Command("ready"));

    var lost = await Record.ExceptionAsync(() => bob.ReadyAsync());

    lost.Should().BeNull("a dropped connection is the player's error to read, not an exception that ends the circuit");
    bob.Session.Error.Should().NotBeNull("the player is told the answer did not arrive");
    (await LedgerAsync(gameId)).Count<V1.PlayerReady>().Should().Be(1, "the server did the work once");
    bob.Session.Game!.Players.Single(p => p.PlayerId == bob.PlayerId).Ready.Should().BeTrue("the re-read after it shows where things stand");
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  [Fact]
  public async Task Keep_the_last_table_when_a_read_cannot_reach_the_app()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    var shown = bob.Session.Game!.Version;

    Exception? failed;
    using (Outage.Begin())
      failed = await Record.ExceptionAsync(() => bob.RefreshAsync());

    failed.Should().BeNull("a push or a page load that cannot re-read leaves the table as it was");
    bob.Session.Game!.Version.Should().Be(shown);
    bob.Session.Error.Should().NotBeNull();
    await bob.RefreshAsync();
    bob.Session.Error.Should().BeNull("the next read that gets through clears it");
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  // --- The hub connection drops and comes back ---

  [Fact]
  public async Task Rejoin_the_group_and_catch_up_when_the_hub_comes_back_within_the_reconnect_window()
  {
    var (gameId, ann, bob) = await LobbyWithBobOutsideTheOutageAsync();

    using (Outage.Begin())
    {
      await Fixture.RestartAsync();                // Ann's hub connection drops with the old host
      await Outage.RefusedConnectsAsync(1);        // and its first reconnect attempt is refused
      await TrackAsync(() => bob.ReadyAsync());    // a move Ann misses while she is cut off
    }

    await ConvergeAsync(gameId, ann);              // the reconnect re-reads: Ann catches up with no push of her own
    await HearsTheNextPushAsync(ann, bob);
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  [Fact]
  public async Task Keep_reconnecting_after_the_reconnect_window_and_catch_up_once_the_hub_is_back()
  {
    var (gameId, ann, bob) = await LobbyWithBobOutsideTheOutageAsync();

    using (Outage.Begin())
    {
      await Fixture.RestartAsync();
      await Outage.RefusedConnectsAsync(4, patience: 6);   // SignalR's own reconnect would have given up
      await TrackAsync(() => bob.ReadyAsync());
    }

    output.WriteLine($"Refused while out: {Outage.RefusedConnects} connection attempts");
    await ConvergeAsync(gameId, ann);
    await HearsTheNextPushAsync(ann, bob);
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  [Fact]
  public async Task Reconnect_at_once_when_the_page_is_back_on_screen_however_long_the_wait_had_to_go()
  {
    var tokens = await SeedAsync(Harness.Seeded.Dealt);
    var ann = Player("Ann");
    await ann.TakeSeatAsync(Seeded, 1, tokens[0]);
    ann.Hub.Beat = TimeSpan.FromHours(1);          // on its own it would not be back within this test
    var heard = ann.PushesReceived;
    using (Outage.Begin())
    {
      await Fixture.RestartAsync();
      await Outage.RefusedConnectsAsync(1);
    }

    await ann.Hub.ShowPageAsync(Seeded, 1, tokens[0], shown: true);

    await ann.WaitForPushesAsync(heard + 1);       // the catch-up after the rejoin
    Outage.RefusedConnects.Should().Be(1);
  }

  [Fact]
  public async Task Get_live_updates_after_all_when_the_first_connection_fails()
  {
    var tokens = await SeedAsync(Harness.Seeded.Dealt);
    var ann = Player("Ann");
    await ann.TakeSeatAsync(Seeded, 1, tokens[0]);
    var heard = ann.PushesReceived;

    using (Outage.Begin())
      await ann.Hub.ConnectAsync(Seeded);          // the table's page opens while the network is out

    await ann.WaitForPushesAsync(heard + 1);
    ann.HubLog.Entries.Should().Contain(e => e.Level == Microsoft.Extensions.Logging.LogLevel.Information, "the page went on without them meanwhile");
  }

  [Fact]
  public async Task Keep_reconnecting_when_the_network_cuts_out_in_the_middle_of_a_reconnect()
  {
    var tokens = await SeedAsync(Harness.Seeded.Dealt);
    var ann = Player("Ann");
    await ann.TakeSeatAsync(Seeded, 1, tokens[0]);
    var heard = ann.PushesReceived;
    Outage.BreakNextConnect();

    await Fixture.RestartAsync();

    await ann.WaitForPushesAsync(heard + 1);       // the catch-up after the rejoin
    Outage.BrokenConnects.Should().Be(1);
  }

  [Fact]
  public async Task Get_live_updates_after_all_when_the_network_cuts_out_in_the_middle_of_the_first_connect()
  {
    var tokens = await SeedAsync(Harness.Seeded.Dealt);
    var ann = Player("Ann");
    await ann.TakeSeatAsync(Seeded, 1, tokens[0]);
    var heard = ann.PushesReceived;
    Outage.BreakNextConnect();

    await ann.Hub.ConnectAsync(Seeded);

    await ann.WaitForPushesAsync(heard + 1);
    Outage.BrokenConnects.Should().Be(1);
  }

  [Fact]
  public async Task Rejoin_the_group_when_the_join_after_a_reconnect_fails()
  {
    var ann = Player("Ann");
    var gameId = 0;
    await TrackAsync(async () =>
    {
      gameId = await ann.CreateGameAsync();
      await ann.SitDownAsync(Team.NorthSouth);
    });
    var failed = Joins.Failed(gameId);
    Joins.Fail(gameId);

    await Fixture.RestartAsync();                  // Ann's hub reconnects to the new host, whose JoinGame fails once
    await failed;
    await TrackAsync(() => AddBotAsync(ann, gameId, Team.EastWest));

    await ConvergeAsync(gameId, ann);
    ann.HubLog.Entries.Should().Contain(e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning,
      "a failed rejoin is logged where it can be seen");
    await AssertSteadyStateAsync(gameId, [ann]);
  }

  [Fact]
  public async Task Start_the_connection_again_when_the_server_closes_it_for_good()
  {
    var ann = Player("Ann");
    var gameId = 0;
    await TrackAsync(async () =>
    {
      gameId = await ann.CreateGameAsync();
      await ann.SitDownAsync(Team.NorthSouth);
    });
    var joined = Joins.JoinsFor(gameId);
    Joins.RefuseConnections();

    await Fixture.RestartAsync();                  // the reconnect is accepted, then closed with no reconnect allowed
    await TrackAsync(() => AddBotAsync(ann, gameId, Team.EastWest));

    await ConvergeAsync(gameId, ann);
    Joins.Refusals.Should().Be(1);
    Joins.JoinsFor(gameId).Should().BeGreaterThan(joined, "the closed connection was started again and rejoined the group");
    var heard = ann.PushesReceived;
    await TrackAsync(() => AddBotAsync(ann, gameId, Team.NorthSouth));
    await ann.WaitForPushesAsync(heard + 1);
    await AssertSteadyStateAsync(gameId, [ann]);
  }

  [Fact]
  public async Task Stop_rejoining_quietly_when_the_page_leaves_mid_rejoin()
  {
    var ann = Player("Ann");
    var gameId = 0;
    await TrackAsync(async () =>
    {
      gameId = await ann.CreateGameAsync();
      await ann.SitDownAsync(Team.NorthSouth);
    });
    using var held = Joins.Hold(gameId);

    await Fixture.RestartAsync();                  // the reconnect's rejoin waits on the new host
    await held.Reached;
    await ann.Hub.DisconnectAsync();               // the page leaves while it waits
    held.Release();

    ann.HubLog.Entries.Should().NotContain(e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning,
      "leaving is not an outage");
  }

  // --- The host goes away mid-command, or while a bot is due ---

  [Fact]
  public async Task Restore_the_seat_and_apply_the_command_at_most_once_when_the_host_is_killed_mid_command()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    var token = bob.Session.Token;
    Task ready;
    using (var held = Commits.Hold(gameId))
    {
      ready = bob.ReadyAsync();
      await held.Reached;                          // the POST is in, its commit has not happened
      await Fixture.KillAsync();
    }

    var outcome = await Record.ExceptionAsync(() => ready);
    var applied = (await LedgerAsync(gameId)).Count<V1.PlayerReady>();
    output.WriteLine($"The killed command: {outcome?.GetType().Name ?? "no exception"}, " +
      $"status {string.Join(",", bob.Http.Exchanges.Where(e => e.Request.EndsWith("/ready")).Select(e => (int)e.Status))}, applied {applied}");
    applied.Should().BeLessThanOrEqualTo(1);

    var reloaded = Player("Bob", bob.Browser);     // the circuit is gone: Bob reloads the table URL
    await reloaded.OpenAsync(gameId, bob.PlayerId);

    reloaded.Session.Token.Should().Be(token, "SeatMemory gives the reloaded page the seat's token");
    reloaded.Session.Me.Should().NotBeNull();
    if (applied == 0)
      await reloaded.ReadyAsync();                 // the player taps again
    (await LedgerAsync(gameId)).Count<V1.PlayerReady>().Should().Be(1);
    // In one process the killed host's pipeline answers a request it was still running with a 500 (its services are
    // disposed); a killed process would drop the connection instead, which is the lost response above.
    var killedAnswers = Fixture.Responses.All.Count(e => (int)e.Status >= 500);
    killedAnswers.Should().BeLessThanOrEqualTo(1);
    await AssertSteadyStateAsync(gameId, [ann, reloaded], injectedServerErrors: killedAnswers);
  }

  [Fact]   // #92: the start's bot recovery sends the due turn again
  public async Task Follow_a_bot_that_was_due_when_the_host_restarted()
  {
    var (gameId, ann) = await BotTableAsync();
    GameResponse due;
    using (var held = Bots.Hold(gameId))           // the bot's turn is on its way when the deploy stops the host
    {
      await ann.ReadyAsync();
      await held.Reached;
      due = await ReadServerAsync(gameId);
      (due.Stage, due.CurrentSeat).Should().Be((GameStage.ReadyToDeal, 1), "the bot on seat 1 is due to deal");
      await Fixture.RestartAsync();
    }

    output.WriteLine($"After the restart: bot turns started {Bots.StartedFor(gameId)}, dead letters [{string.Join("; ", await SteadyState.DeadLettersAsync(Host))}]");

    await SteadyState.BotMovesAsync(() => ReadServerAsync(gameId), Pushes, [ann], due.Version);
    await AssertSteadyStateAsync(gameId, [ann]);
  }

  // --- Two instances on one database, no backplane ---

  [Fact]
  public async Task Miss_a_move_committed_on_the_other_instance_until_the_players_own_next_read()
  {
    var (gameId, ann, bob, second) = await LobbyAcrossTwoInstancesAsync();
    var heard = ann.PushesReceived;

    await second.TrackActivity().DoNotAssertOnExceptionsDetected().ExecuteAndWaitAsync((IMessageContext _) => bob.ReadyAsync());

    var committed = (await ReadServerAsync(gameId)).Version;
    Pushes.SentFor(gameId).Should().Contain(committed, "the instance that committed pushed it, to its own hub's clients");
    ann.PushesReceived.Should().Be(heard, "Ann's hub is on the other instance, which never hears of it");
    ann.Session.Game!.Version.Should().BeLessThan(committed);

    await ann.RefreshAsync();                       // accepted (ADR 0006): Ann catches up on her own next read
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  [Fact]
  public async Task Keep_the_seat_of_a_player_who_catches_up_while_a_deploy_runs_both_servers()
  {
    var tokens = await SeedAsync(Harness.Seeded.Dealt);
    var old = await Fixture.StartSecondInstanceAsync();   // the old server here: what this sets on it goes with it
    old.Services.GetRequiredService<IConfiguration>()[AwayTime.Key] = "1";
    var ann = Player("Ann", live: () => old);             // the ingress sends her requests to the new server; her live connection is still the old one's
    await ann.TakeSeatAsync(Seeded, 1, tokens[0]);
    await ann.Hub.ShowPageAsync(Seeded, 1, tokens[0], shown: true);
    var bob = Player("Bob", live: () => old);
    await bob.TakeSeatAsync(Seeded, 2, tokens[1]);
    await bob.Hub.ShowPageAsync(Seeded, 2, tokens[1], shown: true);
    var cid = Player("Cid");
    await cid.TakeSeatAsync(Seeded, 3, tokens[2]);
    var heard = ann.PushesReceived;
    await TrackAsync(() => cid.BidAsync(Bid.Pass));
    ann.PushesReceived.Should().Be(heard, "the old server never hears of the move");

    await ann.RefreshAsync();                             // what the table does once a bot seems slow (BotWatch)

    ann.Session.Game!.Version.Should().Be((await ReadServerAsync(Seeded)).Version);
    await bob.Hub.DisconnectAsync();                      // Bob really leaves, after Ann's look: once his time is up, hers would be too
    using var window = new CancellationTokenSource(ChaosHold.Patience);
    while ((await LedgerAsync(Seeded)).Count<V1.PlayerLeft>() == 0)
      await Task.Delay(100, window.Token);
    await ann.RefreshAsync();
    ann.Session.Game!.Players.Where(p => p.Left).Select(p => p.PlayerId).Should().Equal(2);
    await AssertSteadyStateAsync(Seeded, [ann]);
  }

  // --- Seat tokens across tabs, a return and a rematch (ADR 0005) ---

  [Fact]
  public async Task Open_the_seat_in_another_tab_and_keep_an_old_tabs_token_valid_after_a_return()
  {
    var tokens = await SeedAsync(Harness.Seeded.Dealt);
    var tab = Player("Ann");
    await tab.TakeSeatAsync(Seeded, 1, tokens[0]);
    var other = Player("Ann", tab.Browser);        // the same browser, another tab: a reload with the remembered seat

    await other.OpenAsync(Seeded, 1);

    other.Session.Token.Should().Be(tokens[0]);
    other.View!.Hand.Should().HaveCount(6, "the token opens the seat's cards");
    (await other.LeaveAsync()).Should().BeTrue();
    (await other.ReturnAsync()).Should().BeTrue("only the token holder takes the seat back");
    await tab.RefreshAsync();
    (await tab.LeaveAsync()).Should().BeTrue("the old tab's token still proves the seat: a return keeps the token");

    var stranger = Player("Mallory");
    await stranger.OpenAsync(Seeded, 1);
    stranger.View!.Hand.Should().BeEmpty("no token, no cards");
    (await stranger.ReturnAsync()).Should().BeFalse();
    stranger.Http.Exchanges.Last(e => e.Request.EndsWith("/return")).Status.Should().Be(HttpStatusCode.Forbidden);
    await AssertSteadyStateAsync(Seeded, [tab, other]);
  }

  [Fact]
  public async Task Keep_the_seats_token_for_a_rematch_started_after_a_reconnect()
  {
    var tokens = await SeedAsync(Harness.Seeded.Won);
    var ann = Player("Ann");
    await ann.TakeSeatAsync(Seeded, 1, tokens[0]);

    await Fixture.RestartAsync();                  // Ann's hub reconnects; her circuit carries on
    await ann.RefreshAsync();
    var rematch = await ann.RematchAsync() ?? throw new InvalidOperationException(ann.Session.Error);
    await ann.OpenAsync(rematch, 1);
    await TrackAsync(() => ann.ReadyAsync());

    ann.Http.Exchanges.Last(e => e.Request.EndsWith("/ready")).Status.Should().Be(HttpStatusCode.OK, "the rematch seat takes the same token");
    (await ann.Memory.TokenForAsync(rematch, 1)).Should().Be(tokens[0]);
    await AssertSteadyStateAsync(rematch, [ann]);
  }

  // --- A restart is nobody's leaving (docs/away.md) ---

  [Fact]
  public async Task Tell_the_new_host_of_the_open_page_so_only_closing_it_there_leaves_the_game()
  {
    var tokens = await SeedAsync(Harness.Seeded.Dealt);
    var ann = Player("Ann");
    await ann.TakeSeatAsync(Seeded, 1, tokens[0]);
    await ann.Hub.ShowPageAsync(Seeded, 1, tokens[0], shown: true);
    var heard = ann.PushesReceived;

    await Fixture.RestartAsync();                  // the old host ends Ann's connection; her page is still open
    await ann.WaitForPushesAsync(heard + 1);       // the catch-up after the rejoin, which says so first
    (await LedgerAsync(Seeded)).Count<V1.PlayerLeft>().Should().Be(0, "a stopping host takes nobody for away");

    Host.Services.GetRequiredService<IConfiguration>()[AwayTime.Key] = "1";
    await ann.Hub.DisconnectAsync();               // now she closes it
    using var window = new CancellationTokenSource(ChaosHold.Patience);
    while ((await LedgerAsync(Seeded)).Count<V1.PlayerLeft>() == 0)
      await Task.Delay(100, window.Token);

    (await ReadServerAsync(Seeded)).Players.Single(p => p.PlayerId == 1).Left.Should().BeTrue("the new host knew whose page it was");
  }

  [Fact]
  public async Task Leave_once_for_a_player_away_too_long_though_the_first_tries_to_store_it_fail()
  {
    await SeedAsync(Harness.Seeded.Dealt);
    var leaver = Host.Services.GetRequiredService<AwayLeaver>();
    Commits.FailWithConcurrencyConflict(Seeded, times: 2);   // two other moves came first

    await leaver.LeaveAsync(Seeded, new PlayerId(1), CancellationToken.None);
    await leaver.LeaveAsync(Seeded, new PlayerId(1), CancellationToken.None);   // they had left already

    Commits.FailuresFor(Seeded).Should().Be(2);
    (await LedgerAsync(Seeded)).Count<V1.PlayerLeft>().Should().Be(1);
  }

  [Fact]
  public async Task Carry_on_when_the_page_cannot_say_whether_it_is_on_screen()
  {
    var (gameId, ann, bob) = await LobbyAsync();

    var failed = await Record.ExceptionAsync(() =>
      ann.Hub.ShowPageAsync(gameId, ann.PlayerId!.Value, ann.Session.Token, shown: true, new CancellationToken(canceled: true)));

    failed.Should().BeNull("it is said again on the next connection");
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  // --- Arrange ---

  /// <summary>A lobby with Ann (NS) on the fixture's ingress and Bob (EW) reaching the current host directly (no outage for him).</summary>
  private async Task<(int GameId, ChaosPlayer Ann, ChaosPlayer Bob)> LobbyWithBobOutsideTheOutageAsync()
  {
    var ann = Player("Ann");
    var bob = Player("Bob", server: () => Fixture.Host);
    var gameId = 0;
    await TrackAsync(async () =>
    {
      gameId = await ann.CreateGameAsync();
      await ann.SitDownAsync(Team.NorthSouth);
      await bob.OpenAsync(gameId);
      await bob.SitDownAsync(Team.EastWest);
    });
    await ConvergeAsync(gameId, ann, bob);
    return (gameId, ann, bob);
  }

  /// <summary>Ann's circuit on the first instance, Bob's on a second one; both seated, both caught up.</summary>
  private async Task<(int GameId, ChaosPlayer Ann, ChaosPlayer Bob, Alba.IAlbaHost Second)> LobbyAcrossTwoInstancesAsync()
  {
    var second = await Fixture.StartSecondInstanceAsync();
    var ann = Player("Ann");
    var bob = Player("Bob", server: () => second);
    var gameId = 0;
    await TrackAsync(async () =>
    {
      gameId = await ann.CreateGameAsync();
      await ann.SitDownAsync(Team.NorthSouth);
    });
    await second.TrackActivity().DoNotAssertOnExceptionsDetected().ExecuteAndWaitAsync((IMessageContext _) => OpenAndSitAsync(bob, gameId));
    await ann.RefreshAsync();
    await ConvergeAsync(gameId, ann, bob);
    return (gameId, ann, bob, second);
  }

  private static async Task OpenAndSitAsync(ChaosPlayer player, int gameId)
  {
    await player.OpenAsync(gameId);
    await player.SitDownAsync(Team.EastWest);
  }

  /// <summary>Bob adds a bot: Ann's page must hear of it through the hub (she is in the game's group again).</summary>
  private async Task HearsTheNextPushAsync(ChaosPlayer ann, ChaosPlayer bob)
  {
    var heard = ann.PushesReceived;
    await TrackAsync(() => bob.AddBotAsync(Team.NorthSouth, BotLevel.Easy));
    await ann.WaitForPushesAsync(heard + 1);
  }

  /// <summary>
  /// Seeds game <see cref="Seeded"/> from <paramref name="events"/> with each person's join carrying a seat token's hash
  /// (the V2 join), and returns the four tokens by seat.
  /// </summary>
  private async Task<string[]> SeedAsync(object[] events)
  {
    string[] tokens = [SeatToken.New(), SeatToken.New(), SeatToken.New(), SeatToken.New()];
    var withTokens = events.Select(e => e is V1.PlayerJoined j
      ? new V2.PlayerJoinedV2(j.PlayerId, j.Name, j.Team, j.Seat, SeatToken.Hash(tokens[j.Seat.Number]))
      : e);
    await Host.SeedGameAsync(Seeded, withTokens);
    return tokens;
  }

  /// <summary>A bot added from <paramref name="player"/>'s seat outside their page (a request the page did not make).</summary>
  private async Task AddBotAsync(ChaosPlayer player, int gameId, Team team) =>
    await Host.AddBotAsync(gameId, player.PlayerId!.Value, team, BotLevel.Easy, await player.Memory.TokenForAsync(gameId, player.PlayerId));
}
