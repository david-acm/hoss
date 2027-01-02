using System.Diagnostics;
using Hoss.Features.GetGame;
using Hoss.Features.LeaveGame;
using Hoss.Features.Lessons;
using Hoss.Features.QuickReactions;
using Hoss.Features.RateLimits;
using Hoss.Features.SummaryReady;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Logging;

namespace Hoss.Ui;

/// <summary>
/// The realtime contract (<c>Hoss.Realtime.GameHub</c>), in one place: connect to <c>/hubs/game</c>, call
/// <c>JoinGame(gameId)</c>, and raise <see cref="GameChanged"/> on each <c>GameChanged</c> push, with the public view it
/// carries (no cards); the page re-reads the game as its player to get their own view, or applies the pushed view when
/// it safely can (<see cref="GameSession.OnPushAsync"/>, issue 405).
/// If the hub can't be reached the UI still refreshes after its own commands.
/// It stays connected for as long as the page is open (#97): a connection that drops, or never came up, is tried again every
/// 2 s for the first minute and then every 30 s, never given up, and at once when the page is back on screen or the device
/// back online (<see cref="ShowPageAsync"/>). After every reconnect it rejoins the game's group (retrying a failed join) and
/// raises <see cref="GameChanged"/> so the page catches up on what it missed.
/// The hub is at the host's <see cref="ApiAddress"/>, like the API.
/// Methods are virtual so component tests can stand in for the socket.
/// </summary>
public class GameHubClient(ApiAddress api, ILogger<GameHubClient> logger, RelayKey? relay = null) : IAsyncDisposable
{
  public const string HubPath = "hubs/game";

  /// <summary>The hub method that puts this connection in a game's group (<c>GameHub.JoinGame(int gameId)</c>).</summary>
  public const string JoinMethod = "JoinGame";

  // The server counts a player whose connection is gone as away (docs/away.md), so the first minute is quick: SignalR's own
  // schedule (0, 2, 10, 30 s) leaves gaps in which a network that is long back would still cost the seat.
  private const int QuickRetries = 30;
  private static readonly TimeSpan Quick = TimeSpan.FromSeconds(2), Slow = TimeSpan.FromSeconds(30);

  /// <summary>How long one try may take in the first minute: on a network that swallows everything it would hang far longer.</summary>
  private static readonly TimeSpan ShortestTry = TimeSpan.FromSeconds(10);

  private HubConnection? _connection;
  private CancellationTokenSource _live = new();

  /// <summary>Cancelled (and replaced) to try again now: ends the wait, or the try, that is under way.</summary>
  private CancellationTokenSource _hurry = new();

  /// <summary>The newest rejoin: a connection that drops during one starts another, and the older one bows out.</summary>
  private int _rejoin;

  /// <summary>
  /// The game changed: raised with the public view the push carried, or with null for a reconnect's catch-up (nothing
  /// was pushed: the page re-reads). A connection hands its pushes over one at a time (#94).
  /// </summary>
  public event Func<GameResponse?, Task>? GameChanged;

  /// <summary>A quick reaction said at the table (<c>Reacted</c>): every screen in the game's group gets it, the sender's too.</summary>
  public event Func<ReactionSent, Task>? Reacted;

  /// <summary>Every seated human waiting on this hand has dismissed the summary: a human dealer's NEXT HAND unlocks early.</summary>
  public event Func<SummaryReadyNotice, Task>? HandSummaryReady;

  /// <summary>The hub method that says a quick reaction (<c>GameHub.React(gameId, playerId, seatToken, reaction)</c>).</summary>
  public const string ReactMethod = QuickReactions.ReactMethod;

  public virtual async Task ConnectAsync(int gameId, CancellationToken ct = default)
  {
    await DisconnectAsync();

    var live = _live = new CancellationTokenSource();
    var connection = new HubConnectionBuilder()
      .WithUrl(new Uri(api.Base, HubPath), Prepare)
      .Build();
    _connection = connection;

    connection.On<GameResponse>("GameChanged", pushed => RaiseGameChangedAsync(pushed, pushed.TraceParent));
    connection.On<ReactionSent>(QuickReactions.ReactedMethod, RaiseReactedAsync);
    connection.On<SummaryReadyNotice>(SummaryReady.ReadyMethod, RaiseHandSummaryReadyAsync);
    // Not SignalR's automatic reconnect, whose waits nothing can cut short: a connection that closes is started again here,
    // until the page leaves. It is a new connection: rejoin the group, then catch up on anything missed meanwhile.
    connection.Closed += _ => live.IsCancellationRequested ? Task.CompletedTask : RejoinAsync(connection, gameId, live.Token);

    try
    {
      await connection.StartAsync(ct);
      await connection.InvokeAsync(JoinMethod, gameId, ct);
      await SayPageAsync(connection, gameId, ct);
    }
    catch (Exception) when (live.IsCancellationRequested)
    {
      // The page left while it was connecting.
    }
    catch (Exception ex) when (!ct.IsCancellationRequested)   // whatever it was: SignalR has many ways to say the network is gone
    {
      logger.LogInformation("No live updates for game {GameId}: {Reason}", gameId, ex.Message);
      _ = RejoinAsync(connection, gameId, live.Token, failedAlready: true);   // the page works without; it has them once this gets through
    }
  }

  /// <summary>
  /// The transport options of the connection <see cref="ConnectAsync"/> opens. The app leaves SignalR's defaults; a
  /// test host that serves the hub in memory (no sockets) overrides this to hand SignalR its handler.
  /// </summary>
  protected virtual void ConfigureConnection(HttpConnectionOptions options)
  {
  }

  /// <summary>
  /// The options of the connection <see cref="ConnectAsync"/> opens: the web host's relay key when it has one (its
  /// circuits' connections all come from the host's own address, so the rate limits leave them to the circuits; ADR
  /// 0012), then <see cref="ConfigureConnection"/>.
  /// </summary>
  public void Prepare(HttpConnectionOptions options)
  {
    if (relay is not null)
      options.Headers[RelayKey.Header] = relay.Value;
    ConfigureConnection(options);
  }

  /// <summary>
  /// The wait after failed attempt <paramref name="retry"/> (0-based; the first is made at once): 2 s for the first minute,
  /// then 30 s for as long as the page is open, and up to a second more so that phones don't all come back in step. A test host overrides it to retry at once.
  /// </summary>
  protected virtual TimeSpan RetryDelay(int retry) =>
    (retry < QuickRetries ? Quick : Slow) + TimeSpan.FromMilliseconds(Random.Shared.Next(1000));

  /// <summary>
  /// Back in the game's group after the connection closed (or, <paramref name="failedAlready"/>, never came up): start it if
  /// it is closed, join, and retry on <see cref="RetryDelay"/> until that works or the page leaves; then the page re-reads.
  /// <see cref="HurryAsync"/> has it try again at once, and quickly from there.
  /// </summary>
  private async Task RejoinAsync(HubConnection connection, int gameId, CancellationToken live, bool failedAlready = false)
  {
    var rejoin = Interlocked.Increment(ref _rejoin);
    try
    {
      for (var retry = 0; ; retry++)
      {
        var hurry = Volatile.Read(ref _hurry).Token;
        if (!failedAlready && await TryJoinAsync(connection, gameId, retry, hurry, live))
          break;
        failedAlready = false;

        await PauseAsync(RetryDelay(retry), hurry, live);
        if (rejoin != Volatile.Read(ref _rejoin))
          return;   // it came up and closed again meanwhile: the rejoin that started then goes on
        if (hurry.IsCancellationRequested)
          retry = -1;
      }
    }
    catch (Exception) when (live.IsCancellationRequested)
    {
      return;   // the page left: nothing to rejoin, nothing to re-read
    }

    await SayPageAsync(connection, gameId, live);   // first: a new connection has said nothing of its page yet
    await RaiseGameChangedAsync();   // a catch-up carries no view: the page re-reads
  }

  private async Task<bool> TryJoinAsync(HubConnection connection, int gameId, int retry, CancellationToken hurry, CancellationToken live)
  {
    using var attempt = CancellationTokenSource.CreateLinkedTokenSource(live, hurry);
    var wait = RetryDelay(retry);
    attempt.CancelAfter(wait > ShortestTry ? wait : ShortestTry);
    var failure = LogLevel.Information;   // no way through: a network that is out, a server restarting
    try
    {
      if (connection.State == HubConnectionState.Disconnected)
        await connection.StartAsync(attempt.Token);
      failure = LogLevel.Warning;   // connected, and yet no updates
      await connection.InvokeAsync(JoinMethod, gameId, attempt.Token);
      return true;
    }
    catch (Exception ex) when (!live.IsCancellationRequested)   // any failure: one that got out would end the retries for good
    {
      logger.Log(failure, "Live updates for game {GameId} are down (attempt {Attempt}): {Reason}", gameId, retry + 1, ex.Message);
      return false;
    }
  }

  /// <summary>Waits before the next try, less when <paramref name="hurry"/> says to try now; throws when the page leaves.</summary>
  private static async Task PauseAsync(TimeSpan delay, CancellationToken hurry, CancellationToken live)
  {
    using var either = CancellationTokenSource.CreateLinkedTokenSource(live, hurry);
    try
    {
      await Task.Delay(delay, either.Token);
    }
    catch (OperationCanceledException) when (!live.IsCancellationRequested)
    {
      // Now, then.
    }
  }

  /// <summary>Tries a connection that is down again now, not after the wait.</summary>
  private Task HurryAsync() => Interlocked.Exchange(ref _hurry, new CancellationTokenSource()).CancelAsync();

  /// <summary>
  /// Starts the live connection afresh, for a page that found its table had moved on with no word from the server: the server at
  /// the other end may be one that a deploy has replaced, which hears of no more moves, or the connection died unnoticed. It comes
  /// back as after any drop (<see cref="RejoinAsync"/>); one that is down already is tried again at once.
  /// </summary>
  public virtual async Task RenewAsync()
  {
    if (_connection is not { State: HubConnectionState.Connected } connection)
    {
      await HurryAsync();
      return;
    }

    logger.LogInformation("The live updates missed a move: connecting again");
    try
    {
      await connection.StopAsync();   // its Closed starts the rejoin
    }
    catch (Exception ex)
    {
      logger.LogInformation("The live connection did not close cleanly: {Reason}", ex.Message);
    }
  }

  /// <summary>Raises <see cref="GameChanged"/> with no pushed view: the page re-reads.</summary>
  protected Task RaiseGameChangedAsync() => GameChanged?.Invoke(null) ?? Task.CompletedTask;

  /// <summary>Raises <see cref="GameChanged"/> with no pushed view, inside the move's trace (<paramref name="traceParent"/>).</summary>
  protected Task RaiseGameChangedAsync(string? traceParent) => RaiseGameChangedAsync(null, traceParent);

  /// <summary>
  /// The trace source of the UI's re-read after a push (<see cref="RaiseGameChangedAsync(GameResponse?, string?)"/>); the web host
  /// records it with the rest of its OpenTelemetry sources (docs/telemetry.md).
  /// </summary>
  public const string TraceSource = "Hoss.Ui";

  private static readonly ActivitySource Tracing = new(TraceSource);

  /// <summary>
  /// Raises <see cref="GameChanged"/> inside the move's trace: the push's W3C <paramref name="traceParent"/> becomes the
  /// parent of what the page does about it (its re-read), so every screen's re-read joins the trace of the move that
  /// caused it. Without a listening tracer (the iOS app) a bare activity still carries the trace onto the HTTP call. A push
  /// without one (an older server) is raised as it always was.
  /// </summary>
  protected async Task RaiseGameChangedAsync(GameResponse? pushed, string? traceParent)
  {
    if (!ActivityContext.TryParse(traceParent, null, out var move))
    {
      await Raise();
      return;
    }

    var before = Activity.Current;
    Activity.Current = null;   // the connection's own context (whatever was current when it opened) is not the parent
    using var reread = Tracing.StartActivity("GameChanged", ActivityKind.Consumer, move)
      ?? new Activity("GameChanged").SetParentId(move.TraceId, move.SpanId, move.TraceFlags).Start();
    try
    {
      await Raise();
    }
    finally
    {
      reread.Stop();
      Activity.Current = before;
    }

    Task Raise() => GameChanged?.Invoke(pushed) ?? Task.CompletedTask;
  }

  protected Task RaiseReactedAsync(ReactionSent sent) => Reacted?.Invoke(sent) ?? Task.CompletedTask;

  /// <summary>
  /// Says a quick reaction from this seat (the seat's token proves it). Null when there is no live connection or the
  /// call fails: a reaction is never retried or queued (it belongs to its moment).
  /// </summary>
  public virtual async Task<ReactOutcome?> ReactAsync(int gameId, int playerId, string? seatToken, string reaction, CancellationToken ct = default)
  {
    if (_connection is not { State: HubConnectionState.Connected } connection)
      return null;
    try
    {
      return await connection.InvokeAsync<ReactOutcome>(ReactMethod, gameId, playerId, seatToken, reaction, ct);
    }
    catch (Exception ex) when (ex is HttpRequestException or HubException or InvalidOperationException or OperationCanceledException)
    {
      logger.LogInformation("A reaction in game {GameId} was not sent: {Reason}", gameId, ex.Message);
      return null;
    }
  }

  /// <summary>The hub method that says whether a seat's page is on screen (<c>GameHub.PageShown(gameId, playerId, seatToken, shown)</c>).</summary>
  public const string PageShownMethod = PageShown.Method;

  /// <summary>What this page last said of itself, said again on every new connection.</summary>
  private SeatPage? _page;

  private sealed record SeatPage(int GameId, int PlayerId, string? SeatToken, bool Shown);

  /// <summary>
  /// Tells the server whether this seat's page is on screen (docs/away.md): a player away for too long counts as having left.
  /// Without a live connection it is kept, and said once there is one; a page on screen has that tried again at once (a phone
  /// cuts the connection of an app in the background).
  /// </summary>
  public virtual Task ShowPageAsync(int gameId, int playerId, string? seatToken, bool shown, CancellationToken ct = default)
  {
    _page = new SeatPage(gameId, playerId, seatToken, shown);
    if (_connection is { State: HubConnectionState.Connected } connection)
      return SayPageAsync(connection, gameId, ct);
    return shown ? HurryAsync() : Task.CompletedTask;
  }

  private async Task SayPageAsync(HubConnection connection, int gameId, CancellationToken ct)
  {
    if (_page is not { } page || page.GameId != gameId)
      return;
    try
    {
      await connection.InvokeAsync<PageShownOutcome>(PageShownMethod, page.GameId, page.PlayerId, page.SeatToken, page.Shown, ct);
    }
    catch (Exception ex)
    {
      // A connection that drops says it again once it is back; an older server does not know the method.
      logger.LogInformation("The page's state in game {GameId} was not sent: {Reason}", gameId, ex.Message);
    }
  }

  /// <summary>The hub method that holds or releases a lesson's bots (<c>GameHub.HoldForLesson(gameId, playerId, seatToken, hold)</c>).</summary>
  public const string HoldForLessonMethod = LessonHold.Method;

  /// <summary>The hub method that records a seated human closing the hand summary (<c>GameHub.DismissHandSummary</c>).</summary>
  public const string DismissHandSummaryMethod = SummaryReady.DismissMethod;

  /// <summary>
  /// LEARN TO PLAY: asks the server to keep this table's bots waiting (<paramref name="hold"/> true) while the learner
  /// reads, or to let them go on. Null when there is no live connection or the call fails: the bots then simply do not
  /// wait (a hold also ends by itself after a minute), so nothing is retried or queued.
  /// </summary>
  public virtual async Task<LessonHoldOutcome?> HoldForLessonAsync(int gameId, int playerId, string? seatToken, bool hold, CancellationToken ct = default)
  {
    if (_connection is not { State: HubConnectionState.Connected } connection)
      return null;
    try
    {
      return await connection.InvokeAsync<LessonHoldOutcome>(HoldForLessonMethod, gameId, playerId, seatToken, hold, ct);
    }
    catch (Exception ex) when (ex is HttpRequestException or HubException or InvalidOperationException or OperationCanceledException)
    {
      logger.LogInformation("A lesson hold in game {GameId} was not sent: {Reason}", gameId, ex.Message);
      return null;
    }
  }

  /// <summary>Tells the server that this seated human closed the hand summary for <paramref name="handNumber"/>.</summary>
  public virtual async Task<SummaryDismissOutcome?> DismissHandSummaryAsync(int gameId, int playerId, string? seatToken, int handNumber, CancellationToken ct = default)
  {
    if (_connection is not { State: HubConnectionState.Connected } connection)
      return null;
    try
    {
      return await connection.InvokeAsync<SummaryDismissOutcome>(DismissHandSummaryMethod, gameId, playerId, seatToken, handNumber, ct);
    }
    catch (Exception ex) when (ex is HttpRequestException or HubException or InvalidOperationException or OperationCanceledException)
    {
      logger.LogInformation("A hand-summary dismiss in game {GameId} was not sent: {Reason}", gameId, ex.Message);
      return null;
    }
  }

  protected Task RaiseHandSummaryReadyAsync(SummaryReadyNotice notice) => HandSummaryReady?.Invoke(notice) ?? Task.CompletedTask;

  public virtual async ValueTask DisposeAsync()
  {
    await DisconnectAsync();
    GC.SuppressFinalize(this);
  }

  /// <summary>Leave the game's live updates (the page is going away).</summary>
  public virtual async Task DisconnectAsync()
  {
    await _live.CancelAsync();   // first, so the closing connection is not started again
    if (_connection is null)
      return;
    await _connection.DisposeAsync();
    _connection = null;
  }
}
