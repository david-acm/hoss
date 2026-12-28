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
/// Once connected it stays connected for as long as the page is open (#97): a dropped connection is retried on SignalR's
/// schedule and then every 30 s, never given up; after every reconnect it rejoins the game's group (retrying a failed
/// join) and raises <see cref="GameChanged"/> so the page catches up on what it missed.
/// The hub is at the host's <see cref="ApiAddress"/>, like the API.
/// Methods are virtual so component tests can stand in for the socket.
/// </summary>
public class GameHubClient(ApiAddress api, ILogger<GameHubClient> logger, RelayKey? relay = null) : IAsyncDisposable
{
  public const string HubPath = "hubs/game";

  /// <summary>The hub method that puts this connection in a game's group (<c>GameHub.JoinGame(int gameId)</c>).</summary>
  public const string JoinMethod = "JoinGame";

  private static readonly TimeSpan[] Schedule = [TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)];

  private HubConnection? _connection;
  private CancellationTokenSource _live = new();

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
      .WithAutomaticReconnect(new KeepTrying(this))
      .Build();

    connection.On<GameResponse>("GameChanged", pushed => RaiseGameChangedAsync(pushed, pushed.TraceParent));
    connection.On<ReactionSent>(QuickReactions.ReactedMethod, RaiseReactedAsync);
    connection.On<SummaryReadyNotice>(SummaryReady.ReadyMethod, RaiseHandSummaryReadyAsync);
    // A reconnect is a new connection: rejoin the group, then catch up on anything missed meanwhile. A connection that
    // closes anyway (the server closed it for good) is started again the same way, until the page leaves.
    connection.Reconnected += _ => RejoinAsync(connection, gameId, live.Token);
    connection.Closed += _ => live.IsCancellationRequested ? Task.CompletedTask : RejoinAsync(connection, gameId, live.Token);

    try
    {
      await connection.StartAsync(ct);
      await connection.InvokeAsync(JoinMethod, gameId, ct);
      _connection = connection;
      await SayPageAsync(connection, gameId, ct);
    }
    catch (Exception ex) when (ex is HttpRequestException or HubException or InvalidOperationException)
    {
      logger.LogInformation("No live updates for game {GameId}: {Reason}", gameId, ex.Message);
      await connection.DisposeAsync();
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
  /// The wait before reconnect attempt <paramref name="retry"/> (0-based): SignalR's default schedule (0, 2, 10, 30 s),
  /// then 30 s for as long as the page is open. A test host overrides it to retry at once.
  /// </summary>
  protected virtual TimeSpan RetryDelay(int retry) => Schedule[Math.Min(retry, Schedule.Length - 1)];

  /// <summary>
  /// Back in the game's group after a reconnect (or a restart of a closed connection): start it if it is closed, join,
  /// and retry on <see cref="RetryDelay"/> until that works or the page leaves; then the page re-reads. While SignalR is
  /// reconnecting again the join fails at once and is retried; SignalR's own <c>Reconnected</c> comes back here too.
  /// </summary>
  private async Task RejoinAsync(HubConnection connection, int gameId, CancellationToken live)
  {
    try
    {
      for (var retry = 0; ; retry++)
      {
        try
        {
          if (connection.State == HubConnectionState.Disconnected)
            await connection.StartAsync(live);
          await connection.InvokeAsync(JoinMethod, gameId, live);
          break;
        }
        catch (Exception ex) when (ex is HttpRequestException or HubException or InvalidOperationException && !live.IsCancellationRequested)
        {
          logger.LogWarning("Live updates for game {GameId} are down (attempt {Attempt}): {Reason}", gameId, retry + 1, ex.Message);
        }

        await Task.Delay(RetryDelay(retry), live);
      }
    }
    catch (Exception) when (live.IsCancellationRequested)
    {
      return;   // the page left: nothing to rejoin, nothing to re-read
    }

    await SayPageAsync(connection, gameId, live);   // first: a new connection has said nothing of its page yet
    await RaiseGameChangedAsync();   // a catch-up carries no view: the page re-reads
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
  /// Without a live connection it is kept, and said once there is one.
  /// </summary>
  public virtual Task ShowPageAsync(int gameId, int playerId, string? seatToken, bool shown, CancellationToken ct = default)
  {
    _page = new SeatPage(gameId, playerId, seatToken, shown);
    return _connection is { State: HubConnectionState.Connected } connection ? SayPageAsync(connection, gameId, ct) : Task.CompletedTask;
  }

  private async Task SayPageAsync(HubConnection connection, int gameId, CancellationToken ct)
  {
    if (_page is not { } page || page.GameId != gameId)
      return;
    try
    {
      await connection.InvokeAsync<PageShownOutcome>(PageShownMethod, page.GameId, page.PlayerId, page.SeatToken, page.Shown, ct);
    }
    catch (Exception ex) when (ex is HttpRequestException or HubException or InvalidOperationException or OperationCanceledException)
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

  /// <summary>SignalR's automatic reconnect on <see cref="RetryDelay"/>, never giving up while the page is open.</summary>
  private sealed class KeepTrying(GameHubClient client) : IRetryPolicy
  {
    public TimeSpan? NextRetryDelay(RetryContext retryContext) => client.RetryDelay((int)Math.Min(retryContext.PreviousRetryCount, int.MaxValue));
  }
}
