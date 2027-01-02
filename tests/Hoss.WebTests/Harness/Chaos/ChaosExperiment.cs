using System.Net.Http.Json;
using Alba;
using Hoss.Domain;
using Hoss.Features.GetGame;
using Microsoft.Extensions.DependencyInjection;
using Polecat;
using Wolverine;
using Wolverine.Tracking;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// Base for a chaos experiment (<c>--filter Category=Chaos</c>): a clean database and cleared seams per test, players that
/// are disposed (their hub connections closed) at the end, and the steady-state checks over the current host.
/// </summary>
[Collection(nameof(ChaosCollection))]
public abstract class ChaosExperiment(ChaosAppFixture fixture) : IAsyncLifetime
{
  private readonly List<ChaosPlayer> _players = [];

  protected ChaosAppFixture Fixture => fixture;
  protected IAlbaHost Host => fixture.Host;
  protected ChaosHubFaults Pushes => fixture.Pushes;
  protected ChaosNotificationGates Notifications => fixture.Notifications;
  protected ChaosBotGates Bots => fixture.Bots;
  protected ChaosCommitFaults Commits => fixture.Commits;
  protected ChaosLoadFaults Loads => fixture.Loads;
  protected ChaosHubJoins Joins => fixture.Joins;
  protected ChaosOutage Outage => fixture.Outage;
  protected IDocumentStore Store => Host.Services.GetRequiredService<IDocumentStore>();

  public Task InitializeAsync() => fixture.ResetAsync();

  public async Task DisposeAsync()
  {
    foreach (var player in _players)
      await player.DisposeAsync();
  }

  /// <summary>
  /// A person's circuit, reaching the current host (or <paramref name="server"/>, for a second instance); <paramref name="live"/>
  /// when their live connection is still on another host than their requests, as in the middle of a deploy.
  /// </summary>
  protected ChaosPlayer Player(string name, ChaosBrowser? browser = null, Func<IAlbaHost>? server = null, Func<IAlbaHost>? live = null)
  {
    var player = new ChaosPlayer(name, server ?? fixture.Current, browser, fixture.Outage, live);
    _players.Add(player);
    return player;
  }

  /// <summary>The public table (no viewer) as the current host serves it.</summary>
  protected Task<GameResponse> ReadServerAsync(int gameId) => ReadAsync(fixture.Current, gameId);

  protected static async Task<GameResponse> ReadAsync(Func<IAlbaHost> server, int gameId)
  {
    using var http = new HttpClient(new ChaosIngress(server)) { BaseAddress = ChaosIngress.BaseAddress };
    return (await http.GetFromJsonAsync<GameResponse>($"api/games/{gameId}"))!;
  }

  protected Task<Ledger> LedgerAsync(int gameId) => SteadyState.LedgerAsync(Store, gameId);

  /// <summary>
  /// Runs <paramref name="act"/> and waits for every message it causes, failures included (Wolverine tracking), for
  /// <see cref="ChaosHold.Patience"/> at most like every other wait of the harness. Not Wolverine's 5 s default: a host the
  /// fixture has just started (the collection's first, or one after a restart) compiles its handlers and endpoints on
  /// their first use (Development's dynamic codegen), and on a busy CI runner the first lobby took 4-5 s of it (#243).
  /// </summary>
  protected Task<ITrackedSession> TrackAsync(Func<Task> act) =>
    Host.TrackActivity().Timeout(ChaosHold.Patience).DoNotAssertOnExceptionsDetected().ExecuteAndWaitAsync((IMessageContext _) => act());

  protected Task ConvergeAsync(int gameId, params ChaosPlayer[] players) =>
    SteadyState.ConvergeAsync(() => ReadServerAsync(gameId), Pushes, players);

  /// <summary>
  /// The whole steady state once the fault has cleared: convergence, no stuck table, a consistent ledger, fold equals
  /// snapshot, no 5xx (beyond <paramref name="injectedServerErrors"/>), monotonic views and no dead letters. The bots
  /// move on first (each within the window), so the reads compared are of a quiet table.
  /// </summary>
  protected async Task AssertSteadyStateAsync(int gameId, ChaosPlayer[] players, int injectedServerErrors = 0)
  {
    await SteadyState.SettleAsync(() => ReadServerAsync(gameId), Pushes, players);
    await ConvergeAsync(gameId, players);
    await SteadyState.NoStuckTableAsync(() => ReadServerAsync(gameId), Pushes, players);
    SteadyState.Consistent(await LedgerAsync(gameId));
    await SteadyState.FoldEqualsSnapshotAsync(Store, () => ReadServerAsync(gameId), gameId);
    SteadyState.NoServerErrors(fixture.Responses.All, injectedServerErrors);
    SteadyState.Monotonic(players);
    players.SelectMany(p => p.PushFaults).Should().BeEmpty("every push a player received was applied");
    await SteadyState.NoDeadLettersAsync(Host);
  }

  /// <summary>
  /// After a restart or a kill: once the bots have played on, each person's page reads the table again, as a real one
  /// does when it reloads (a Blazor Server circuit, its hub client included, dies with the process; the reconnect modal
  /// reloads the page). A <see cref="ChaosPlayer"/> outlives the stop instead, and its hub reconnects only on SignalR's
  /// backoff (0, 2, 10, 30 s), so without this it would miss whatever the new host did in its first seconds.
  /// </summary>
  protected async Task PagesReloadAsync(int gameId, params ChaosPlayer[] players)
  {
    await SteadyState.SettleAsync(() => ReadServerAsync(gameId), Pushes, []);
    foreach (var player in players)
      await player.RefreshAsync();
  }

  /// <summary>
  /// Plays the game from where it is, every person moving as their page allows (<see cref="ChaosPlayer.MoveAsync"/>) and
  /// the bots on their own, until <paramref name="done"/> holds for the ledger. Converges before every move.
  /// </summary>
  protected async Task PlayUntilAsync(int gameId, Func<Ledger, bool> done, params ChaosPlayer[] players)
  {
    for (var moves = 0; moves < 500; moves++)
    {
      if (done(await LedgerAsync(gameId)))
        return;

      await ConvergeAsync(gameId, players);
      var mover = players.FirstOrDefault(p => p.HasLegalMove);
      if (mover is not null)
      {
        await mover.MoveAsync();
        continue;
      }

      // No page offers a move. A bot may have moved since the players converged, handing the turn to a person whose
      // page has not heard yet: converge again (and check done) rather than call that table stuck. A bot to move is
      // waited for; only a person to move whose page shows this very version and offers nothing is a stuck table.
      var server = await ReadServerAsync(gameId);
      if (players.Any(p => p.Session.Game?.Version != server.Version) || done(await LedgerAsync(gameId)))
        continue;
      if (SteadyState.SeatToMove(server) is { } seat && server.Players.Single(p => p.Seat == seat).Bot is not null)
      {
        await SteadyState.BotMovesAsync(() => ReadServerAsync(gameId), Pushes, players, server.Version);
        continue;
      }

      await SteadyState.NoStuckTableAsync(() => ReadServerAsync(gameId), Pushes, players);
    }

    throw new InvalidOperationException($"Game {gameId} did not get there in 500 moves: {await LedgerAsync(gameId)}");
  }

  /// <summary>A lobby with Ann (NS, seat 0) and Bob (EW, seat 1) seated through their own pages, neither ready.</summary>
  /// <param name="applyPushes">Both pages apply a push's view when safe, as the <c>PushPayload</c> flag has the table do (#405).</param>
  protected async Task<(int GameId, ChaosPlayer Ann, ChaosPlayer Bob)> LobbyAsync(bool applyPushes = false)
  {
    var ann = Player("Ann");
    var bob = Player("Bob");
    ann.Session.ApplyPushes = bob.Session.ApplyPushes = applyPushes;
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

  /// <summary>
  /// Ann (NS, seat 0) with three Easy bots (her partner on seat 2, East-West on 1 and 3), all ready but Ann. Her ready
  /// makes the bot on seat 1 the dealer, due at once.
  /// </summary>
  protected async Task<(int GameId, ChaosPlayer Ann)> BotTableAsync()
  {
    var gameId = await Host.CreateGameAsync();
    var joined = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);
    foreach (var team in new[] { Team.NorthSouth, Team.EastWest, Team.EastWest })
      await Host.AddBotAsync(gameId, joined.PlayerId, team, BotLevel.Easy);

    var ann = Player("Ann");
    await TrackAsync(() => ann.TakeSeatAsync(gameId, joined.PlayerId, joined.SeatToken));
    await ConvergeAsync(gameId, ann);
    return (gameId, ann);
  }
}
