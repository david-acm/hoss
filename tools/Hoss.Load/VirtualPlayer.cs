using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Features.SummaryReady;
using Hoss.Ui;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.Extensions.Logging;

namespace Hoss.Load;

/// <summary>
/// One virtual person: the game's own client (<see cref="GameSession"/>: the seat token in <c>X-Hoss-Seat</c>, a random
/// visit id in <c>X-Hoss-Visit</c>, the 409 retry, the re-read after every command and the version guard) and its own
/// <see cref="GameHubClient"/> connection, both over a <see cref="MeasuringHandler"/>. A push is answered the way the table
/// page answers it, one at a time (<c>Game.razor</c>: <c>Hub.GameChanged += pushed =&gt;
/// InvokeAsync(() =&gt; Session.OnPushAsync(pushed))</c>): a re-read as this seat, or with <paramref name="applyPushes"/> (the
/// target's <c>PushPayload</c> flag, #405) the pushed view when it safely can; timed from the push's arrival to the end.
/// </summary>
public sealed class VirtualPlayer : IAsyncDisposable
{
  private readonly Measurements _measurements;
  private readonly TimeProvider _clock;
  private readonly HttpClient _http;
  private readonly LoadHubClient _hub;
  private readonly HubLog _hubLog = new();
  private readonly SemaphoreSlim _circuit = new(1, 1);
  private readonly Action _changed;
  private readonly BotMoveTracker? _bots;

  /// <summary>A person named <paramref name="name"/> playing against <paramref name="target"/>, every call and push timed into <paramref name="measurements"/>.</summary>
  /// <param name="changed">Called whenever this person's view may have changed (a command, a push).</param>
  /// <param name="bots">The table's bot tracker when this person sits at a bot table (one person per such table).</param>
  /// <param name="applyPushes">Apply a push's view when safe instead of re-reading (<see cref="GameSession.ApplyPushes"/>).</param>
  public VirtualPlayer(
    string name, Uri target, Measurements measurements, TimeProvider clock, Action changed, BotMoveTracker? bots = null, bool applyPushes = false)
  {
    _measurements = measurements;
    _clock = clock;
    _changed = changed;
    _bots = bots;
    _http = new HttpClient(new MeasuringHandler(measurements, clock) { InnerHandler = new SocketsHttpHandler() })
    {
      BaseAddress = target,
      Timeout = TimeSpan.FromSeconds(30),
    };
    Session = new GameSession(_http, clock) { Name = name, ApplyPushes = applyPushes };
    Session.Changed += changed;
    _hub = new LoadHubClient(target, _hubLog, measurements, clock);
    _hub.GameChanged += OnPushAsync;
  }

  public GameSession Session { get; }

  public int? PlayerId => Session.PlayerId;

  /// <summary>The last hand whose summary this person closed (or is about to: the table sets it when it decides to).</summary>
  public int? Dismissed { get; set; }

  /// <summary>Opens the live connection and joins the game's group, timed as <c>hub:connect</c>.</summary>
  public async Task<bool> ConnectAsync(int gameId, CancellationToken ct)
  {
    var started = _clock.GetTimestamp();
    var before = _hubLog.Failures;
    await _hub.ConnectAsync(gameId, ct);
    var ok = _hubLog.Failures == before;
    _measurements.Record(Measurements.Hub + "connect", _clock.GetElapsedTime(started), ok ? "ok" : "failed", failed: !ok);
    return ok;
  }

  /// <summary>Sends <paramref name="move"/> through the client; true when the server took it.</summary>
  public async Task<bool> PlayAsync(Move move, CancellationToken ct)
  {
    switch (move)
    {
      case ReadyUp:
        await Session.ReadyAsync(ct);
        return Session.Error is null;
      case Deal:
        await Session.DealAsync(ct);
        return Session.Error is null;
      case PlaceBid bid:
        return await Session.PlaceBidAsync(bid.Bid, ct);
      case NameTrump trump:
        return await Session.SelectTrumpAsync(trump.Suit, ct);
      case AskPartner ask:
        return await Session.AskPartnerCardAsync(ask.Ask, ask.Discard, ct);
      case GiveCard give:
        return await Session.GivePartnerCardAsync(give.Card, ct);
      case PlayCard play:
        return await Session.PlayCardAsync(play.Card, ct);
      default:
        throw new ArgumentOutOfRangeException(nameof(move), move, "Not a move a person makes.");
    }
  }

  /// <summary>Closes the hand summary (CONTINUE): one hub call, timed as <c>hub:DismissHandSummary</c>.</summary>
  public async Task DismissAsync(int handNumber, CancellationToken ct)
  {
    if (Session is not { GameId: { } gameId, PlayerId: { } me })
      return;
    var started = _clock.GetTimestamp();
    var outcome = await _hub.DismissHandSummaryAsync(gameId, me, Session.Token, handNumber, ct);
    var ok = outcome is SummaryDismissOutcome.Recorded or SummaryDismissOutcome.AllReady or SummaryDismissOutcome.StaleHand;
    _measurements.Record(Measurements.Hub + SummaryReady.DismissMethod, _clock.GetElapsedTime(started), outcome?.ToString() ?? "no-answer", failed: !ok);
  }

  private async Task OnPushAsync(GameResponse? pushed)
  {
    var arrived = _measurements.Now;
    var started = _clock.GetTimestamp();
    await _circuit.WaitAsync();
    try
    {
      var handled = await Session.OnPushAsync(pushed);
      var view = Session.Game;
      _measurements.Record(Measurements.PushReread, _clock.GetElapsedTime(started), view is null ? "failed" : handled.ToString().ToLowerInvariant(), failed: view is null);
      if (view is not null && _bots?.Observe(view, arrived) is { } gap)
      {
        _measurements.Record(Measurements.BotGap, gap, "ok", failed: false);
        _measurements.Record(Measurements.BotLateness, gap > BotMoveTracker.ExpectedMax ? gap - BotMoveTracker.ExpectedMax : TimeSpan.Zero, "ok", failed: false);
      }
    }
    finally
    {
      _circuit.Release();
    }

    _changed();
  }

  public async ValueTask DisposeAsync()
  {
    Session.Changed -= _changed;
    _hub.GameChanged -= OnPushAsync;
    await _hub.DisposeAsync();
    _http.Dispose();
    _circuit.Dispose();
  }

  /// <summary>The real hub client, addressed at the target, its negotiate timed like any other call.</summary>
  private sealed class LoadHubClient(Uri target, HubLog log, Measurements measurements, TimeProvider clock)
    : GameHubClient(new LoadNavigation(target), log, new ApiAddress(target))
  {
    protected override void ConfigureConnection(HttpConnectionOptions options) =>
      options.HttpMessageHandlerFactory = inner => new MeasuringHandler(measurements, clock) { InnerHandler = inner };
  }

  /// <summary>The page's address: the hub client resolves nothing against it (the API address is set), but needs one.</summary>
  private sealed class LoadNavigation : NavigationManager
  {
    public LoadNavigation(Uri target) => Initialize(target.ToString(), target.ToString());

    protected override void NavigateToCore(string uri, bool forceLoad) => Uri = ToAbsoluteUri(uri).ToString();
  }

  /// <summary>Counts the hub client's "No live updates" lines: its only sign that a connect failed.</summary>
  private sealed class HubLog : ILogger<GameHubClient>
  {
    private int _failures;

    public int Failures => Volatile.Read(ref _failures);

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
      if (formatter(state, exception).StartsWith("No live updates", StringComparison.Ordinal))
        Interlocked.Increment(ref _failures);
    }
  }
}
