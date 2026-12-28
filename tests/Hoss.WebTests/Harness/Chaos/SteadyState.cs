using System.Net;
using System.Text.Json;
using Alba;
using FluentAssertions.Execution;
using Hoss.Domain;
using Hoss.Features.GetGame;
using JasperFx.Events;
using Microsoft.Extensions.DependencyInjection;
using Polecat;
using Wolverine.Persistence.Durability.DeadLetterManagement;
using Wolverine.Runtime;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// The part of a game every seat sees alike and only the server decides: everything in a <see cref="GameResponse"/>
/// except what is the viewer's own (<see cref="GameResponse.Hand"/>, <see cref="GameResponse.ReceivedCard"/>, its legal and next plays, its bids) (stage, whose
/// move, bids, trump, the trick, tricks taken, scores, winner, seats, history, ...), and the stream
/// <see cref="Version"/> it was read at. Two views are the same table when these are equal. While several players answer a Hoss,
/// each reads their own seat as the current one: <see cref="GameResponse.AskedSeats"/> is what every seat sees alike.
/// </summary>
public sealed record SharedView(long Version, string Table)
{
  public static SharedView Of(GameResponse view) =>
    new(view.Version, JsonSerializer.Serialize(view with { Hand = [], ReceivedCard = null, LegalPlays = [], NextPlays = [], LegalBids = [],
      CurrentSeat = view.AskedSeats.Count > 1 ? null : view.CurrentSeat }, JsonSerializerOptions.Web));

  public override string ToString() => $"v{Version} {Table}";
}

/// <summary>A game's stream as stored: the exactly-once ledger.</summary>
public sealed record Ledger(int GameId, IReadOnlyList<IEvent> Events)
{
  public long Version => Events.Count == 0 ? 0 : Events[^1].Version;

  public IReadOnlyList<object> Data => [.. Events.Select(e => e.Data)];

  public int Count<TEvent>() => Events.Count(e => e.Data is TEvent);

  /// <summary>
  /// How many times hand <paramref name="hand"/> was dealt: once, however often its deal was retried or delivered. Count
  /// one hand, not every deal: on a bot table the bots can deal on with nobody acting (Ann's bot partner hosses, skips
  /// the card ask, Ann sits out, the bots play and deal the next hand; #355), which is a next hand, not a second deal.
  /// </summary>
  public int Deals(int hand) => Events.Count(e => e.Data is HossEvents.V1.HandDealt d && d.HandNumber == hand);

  public override string ToString() => string.Join(", ", Events.Select(e => $"{e.Version}:{e.Data.GetType().Name}"));
}

/// <summary>
/// The steady-state hypothesis of every chaos experiment (#90), as reusable checks: an experiment injects its fault,
/// clears it (in <c>finally</c>), then asserts these. Every wait here waits on something happening (a player's session
/// changing, a push being attempted), bounded by <see cref="ConvergenceWindow"/>; never on a fixed sleep.
/// </summary>
public static class SteadyState
{
  /// <summary>
  /// The seat whose move the table waits on: the current one, except that of the players asked about a Hoss at the same
  /// time a bot's comes first, since it answers by itself.
  /// </summary>
  public static int? SeatToMove(GameResponse server) =>
    server.AskedSeats.Where(seat => server.Players.Single(p => p.Seat == seat).Bot is not null).Cast<int?>().FirstOrDefault() ?? server.CurrentSeat;

  /// <summary>How long after a fault clears the players (and a due bot) may take to catch up.</summary>
  public static readonly TimeSpan ConvergenceWindow = TimeSpan.FromSeconds(5);

  /// <summary>
  /// 1. Convergence: within <see cref="ConvergenceWindow"/> every player's session shows the server's table
  /// (<c>GET /api/games/{id}</c>, re-read on every change, so a bot still moving is followed, not raced).
  /// </summary>
  public static async Task ConvergeAsync(Func<Task<GameResponse>> readServer, ChaosHubFaults pushes, IReadOnlyCollection<ChaosPlayer> players)
  {
    using var window = new CancellationTokenSource(ConvergenceWindow);
    while (true)
    {
      var changed = AnyChangeAsync(players, pushes, window.Token);   // taken before reading, so no change is missed
      var server = SharedView.Of(await readServer());
      var diverged = Diverged(players, server);
      if (diverged.Count == 0)
        return;

      try
      {
        await changed;
      }
      catch (OperationCanceledException) when (window.IsCancellationRequested)
      {
        server = SharedView.Of(await readServer());
        Diverged(players, server).Should().BeEmpty(
          $"every player's session converges on the server's table within {ConvergenceWindow.TotalSeconds:0}s (server: {server})");
        return;
      }
    }
  }

  /// <summary>
  /// 2. No stuck table: when a person is to move, their page offers a legal move; when a person who left is to move,
  /// someone at the table can give the seat to a bot; when a bot is to move, it moves within
  /// <see cref="ConvergenceWindow"/>. Assumes the players have converged.
  /// </summary>
  public static async Task NoStuckTableAsync(Func<Task<GameResponse>> readServer, ChaosHubFaults pushes, IReadOnlyCollection<ChaosPlayer> players)
  {
    var server = await readServer();
    if (server.Stage is GameStage.Lobby or GameStage.Finished || SeatToMove(server) is not { } seat)
      return;

    var at = server.Players.Single(p => p.Seat == seat);
    if (at.Bot is not null)
    {
      await BotMovesAsync(readServer, pushes, players, server.Version);
      return;
    }

    if (at.Left)
    {
      players.Should().Contain(p => p.View != null && p.View.CanReplace(seat),
        $"seat {seat} waits for its player, so someone still at the table must be able to give it to a bot");
      return;
    }

    if (players.SingleOrDefault(p => p.PlayerId == at.PlayerId) is { } mover)
      mover.HasLegalMove.Should().BeTrue($"{mover.Name} (seat {seat}) is to move at v{server.Version} ({server.Stage}) and the page must offer a legal move");
  }

  /// <summary>
  /// Lets the bots finish: while a bot is to move, waits for it to move (each within <see cref="ConvergenceWindow"/>).
  /// Returns once a person (or nobody) is to move, so the table is quiet for the checks that compare reads.
  /// </summary>
  public static async Task SettleAsync(Func<Task<GameResponse>> readServer, ChaosHubFaults pushes, IReadOnlyCollection<ChaosPlayer> players)
  {
    for (var moves = 0; moves < 200; moves++)
    {
      var server = await readServer();
      if (server.Stage is GameStage.Lobby or GameStage.Finished || SeatToMove(server) is not { } seat
          || server.Players.Single(p => p.Seat == seat).Bot is null)
        return;
      await BotMovesAsync(readServer, pushes, players, server.Version);
    }

    throw new InvalidOperationException("The bots kept moving for 200 moves without a person to move.");
  }

  /// <summary>
  /// Waits until the server's table moves past <paramref name="version"/> (a due bot moved), within <paramref name="within"/>
  /// (<see cref="ConvergenceWindow"/> by default; longer for a recovery after a restart).
  /// </summary>
  public static async Task BotMovesAsync(Func<Task<GameResponse>> readServer, ChaosHubFaults pushes, IReadOnlyCollection<ChaosPlayer> players, long version, TimeSpan? within = null)
  {
    var limit = within ?? ConvergenceWindow;
    using var window = new CancellationTokenSource(limit);
    while (true)
    {
      var changed = AnyChangeAsync(players, pushes, window.Token);
      var server = await readServer();
      if (server.Version > version)
        return;
      try
      {
        await changed;
      }
      catch (OperationCanceledException) when (window.IsCancellationRequested)
      {
        (await readServer()).Version.Should().BeGreaterThan(version,
          $"the bot on seat {SeatToMove(server)} was to move at v{version} and must move within {limit.TotalSeconds:0}s");
        return;
      }
    }
  }

  /// <summary>The stream as stored (Polecat <c>FetchStreamAsync</c>).</summary>
  public static async Task<Ledger> LedgerAsync(IDocumentStore store, int gameId)
  {
    await using var session = store.QuerySession();
    return new Ledger(gameId, await session.Events.FetchStreamAsync(GameId.StreamKeyFor(gameId)));
  }

  /// <summary>
  /// 3. Exactly-once ledger: the stream's versions run 1..N with no gap or repeat, it starts with the game's creation, and
  /// no error event was ever appended (validation-as-events: rejections are returned, never stored).
  /// </summary>
  public static void Consistent(Ledger ledger)
  {
    using var scope = new AssertionScope($"the ledger of game {ledger.GameId}");
    ledger.Events.Select(e => e.Version).Should().Equal(Enumerable.Range(1, ledger.Events.Count).Select(v => (long)v), "versions are contiguous");
    ledger.Data.FirstOrDefault().Should().BeOfType<HossEvents.V1.GameCreated>();
    ledger.Data.OfType<IHossError>().Should().BeEmpty("a rejected command appends nothing");
  }

  /// <summary>3. A rejected or failed command appended nothing: the stream is exactly what it was.</summary>
  public static void NothingAppended(Ledger before, Ledger after) =>
    after.ToString().Should().Be(before.ToString(), "a rejected or failed command appends nothing");

  /// <summary>
  /// 4. Fold equals snapshot: folding the stored events gives the stored Inline snapshot, and the server's public view
  /// (scores included) is the view of that fold. Read when the game is quiet (no bot about to move).
  /// </summary>
  public static async Task FoldEqualsSnapshotAsync(IDocumentStore store, Func<Task<GameResponse>> readServer, int gameId)
  {
    var ledger = await LedgerAsync(store, gameId);
    var folded = HossGame.Fold(null, ledger.Data);
    folded.Version = ledger.Version;

    await using var session = store.QuerySession();
    var snapshot = await session.LoadAsync<HossGame>(GameId.StreamKeyFor(gameId));
    // CurrentTrick is derived from Trump, TrickLeader and TrickPlays (compared), and its Winner throws mid-trick.
    snapshot.Should().BeEquivalentTo(folded, o => o.ComparingRecordsByMembers().Excluding(g => g.CurrentTrick),
      "the Inline snapshot is the fold of its stream");

    var view = await readServer();
    view.Version.Should().Be(ledger.Version, "the game was quiet while the fold was compared");
    // Series comes from the rematch chain (other streams), not from this stream's fold: GetGame adds it on top of the view.
    view.Should().BeEquivalentTo(GameView.For(folded, viewer: null), o => o.ComparingRecordsByMembers().Excluding(v => v.Series),
      "the server shows the fold (scores included)");
  }

  /// <summary>5. No 5xx from any game route (400 and 409 are answers, not failures), except those a test injected.</summary>
  public static void NoServerErrors(IEnumerable<ChaosExchange> exchanges, int injected = 0) =>
    exchanges.Where(e => e.Request.Contains("/api/", StringComparison.Ordinal) && (int)e.Status >= 500).Should().HaveCount(injected,
      injected == 0 ? "a game route never answers with a server error" : "only the injected failures answered with a server error");

  /// <summary>6. Monotonic view: within one mount, no player's page ever showed an older version than it already had.</summary>
  public static void Monotonic(IEnumerable<ChaosPlayer> players)
  {
    foreach (var player in players)
      foreach (var mount in player.Shown.GroupBy(s => s.Mount))
        mount.Select(s => s.Version).Should().BeInAscendingOrder($"{player.Name}'s table never goes back in time (mount {mount.Key})");
  }

  /// <summary>7. No dead letters: Wolverine's dead-letter storage (in the <c>hoss</c> schema) holds nothing.</summary>
  public static async Task NoDeadLettersAsync(IAlbaHost host)
  {
    var deadLetters = await DeadLettersAsync(host);
    deadLetters.Should().BeEmpty("no game message is dead-lettered");
  }

  /// <summary>The dead letters stored for the host's database: message type and exception, one line each.</summary>
  public static async Task<IReadOnlyList<string>> DeadLettersAsync(IAlbaHost host)
  {
    var storage = host.Services.GetRequiredService<IWolverineRuntime>().Storage;
    var results = await storage.DeadLetters.QueryAsync(new DeadLetterEnvelopeQuery { PageSize = 100 }, CancellationToken.None);
    return [.. results.Envelopes.Select(e => $"{e.MessageType}: {e.ExceptionType} {e.ExceptionMessage}")];
  }

  private static List<string> Diverged(IReadOnlyCollection<ChaosPlayer> players, SharedView server) =>
    [.. players
      .Select(p => (p.Name, View: p.Session.Game is { } game ? SharedView.Of(game) : null))
      .Where(p => p.View != server)
      .Select(p => $"{p.Name}: {p.View?.ToString() ?? "no table"}")];

  private static Task AnyChangeAsync(IReadOnlyCollection<ChaosPlayer> players, ChaosHubFaults pushes, CancellationToken ct) =>
    Task.WhenAny(players.Select(p => p.NextChangeAsync(ct)).Append(pushes.NextAttemptAsync(ct))).Unwrap();
}
