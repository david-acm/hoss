namespace Hoss.Ui;

/// <summary>What the connection status notice says for issue 332; <see cref="None"/> shows nothing.</summary>
public enum ConnectionNotice
{
  /// <summary>Connected: no notice.</summary>
  None,

  /// <summary>The device has no network, or the server can't be reached.</summary>
  Offline,

  /// <summary>The server is slow to answer, or the connection is still being established.</summary>
  Trying,

  /// <summary>The network is back and the server is being reached again.</summary>
  Reconnecting,
}

/// <summary>
/// Whether the player can reach the game server, shown up front for issue 332 by <c>Layout/ConnectionBanner</c> on every
/// screen, so an offline or stalled connection is said before a tap fails. One per circuit (scoped).
/// The device's own word comes from the browser (<c>navigator.onLine</c>, its online/offline events, and the page
/// becoming visible again: <c>wwwroot/hoss-connection.js</c>). The server's comes from a check of
/// <c>GET /health/live</c> (the host's liveness probe: it answers while the process does, wakes no database and is no
/// part of the app's API contract) when the page opens, and again while the server is unreachable, every
/// <see cref="RetryEvery"/>, and the moment the network comes back, so the notice clears by itself. A healthy
/// connection is never polled. A check, or any call of the page's (<see cref="Calling"/>), still waiting after
/// <see cref="SlowAfter"/> is a slow connection: most often a server that was asleep (docs/waiting.md).
/// </summary>
public sealed class ConnectionStatus : IDisposable
{
  /// <summary>The host's liveness probe, relative to the API address.</summary>
  public const string CheckPath = "health/live";

  /// <summary>A check unanswered for this long is a slow connection.</summary>
  public static readonly TimeSpan SlowAfter = TimeSpan.FromSeconds(2.5);

  /// <summary>How often the server is checked again while it can't be reached.</summary>
  public static readonly TimeSpan RetryEvery = TimeSpan.FromSeconds(5);

  private readonly HttpClient _http;
  private readonly TimeProvider _clock;
  private readonly Lock _gate = new();
  private readonly CancellationTokenSource _gone = new();

  private bool _deviceOffline;
  private bool _unreachable;
  private bool _slow;
  private int _slowCalls;
  private bool _reconnecting;
  private bool _checking;
  private ITimer? _slowTimer;
  private ITimer? _retryTimer;

  public ConnectionStatus(HttpMessageHandler handler, ApiAddress api, TimeProvider clock)
  {
    _http = new HttpClient(handler, disposeHandler: false) { BaseAddress = api.Base };
    _clock = clock;
  }

  /// <summary>What the notice says now.</summary>
  public ConnectionNotice Notice
  {
    get
    {
      lock (_gate)
      {
        if (_deviceOffline || _unreachable)
          return ConnectionNotice.Offline;
        if (_reconnecting)
          return ConnectionNotice.Reconnecting;
        return _slow || _slowCalls > 0 ? ConnectionNotice.Trying : ConnectionNotice.None;
      }
    }
  }

  /// <summary>The <see cref="Notice"/> changed.</summary>
  public event Action? Changed;

  /// <summary>The browser says whether the device has a network (<c>navigator.onLine</c>).</summary>
  public void BrowserOnline(bool online)
  {
    bool checkNow;
    lock (_gate)
    {
      var wasOffline = _deviceOffline || _unreachable;
      _deviceOffline = !online;
      checkNow = online && wasOffline;
      if (checkNow)
        _reconnecting = true;
      if (!online)
      {
        _reconnecting = false;
        _slow = false;
      }
    }

    Notify();
    if (checkNow)
      _ = CheckAsync();
  }

  /// <summary>
  /// One of the page's calls is on its way to the server (<see cref="WaitingCalls"/>); disposed once it is answered or
  /// failed. Still waiting after <see cref="SlowAfter"/>, it counts as a slow connection like a check does: the server may
  /// have gone to sleep since the page opened (docs/waiting.md), and the player has tapped something.
  /// </summary>
  public IDisposable Calling() => new Call(this);

  /// <summary>Asks the server once whether it is there, unless a check is already on its way.</summary>
  public async Task CheckAsync(CancellationToken ct = default)
  {
    lock (_gate)
    {
      if (_checking)
        return;
      _checking = true;
      _retryTimer?.Dispose();
      _retryTimer = null;
      _slowTimer?.Dispose();
      _slowTimer = _clock.CreateTimer(_ => Slow(), null, SlowAfter, Timeout.InfiniteTimeSpan);
    }

    var reached = false;
    try
    {
      using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _gone.Token);
      using var response = await _http.GetAsync(CheckPath, linked.Token);
      reached = true;   // any answer, whatever its status: the server is there
    }
    catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException)
    {
      reached = false;
    }

    lock (_gate)
    {
      _checking = false;
      _slowTimer?.Dispose();
      _slowTimer = null;
      _slow = false;
      if (_gone.IsCancellationRequested)
        return;
      if (reached)
      {
        _unreachable = false;
        _reconnecting = false;
      }
      else
      {
        _unreachable = !_deviceOffline;
        _reconnecting = false;
        _retryTimer = _clock.CreateTimer(_ => _ = CheckAsync(), null, RetryEvery, Timeout.InfiniteTimeSpan);
      }
    }

    Notify();
  }

  private void Slow()
  {
    lock (_gate)
    {
      if (!_checking || _deviceOffline)
        return;
      _slow = true;
    }

    Notify();
  }

  private void Notify() => Changed?.Invoke();

  /// <summary>One call: slow once <see cref="SlowAfter"/> has gone by, until it is disposed.</summary>
  private sealed class Call : IDisposable
  {
    private readonly ConnectionStatus _status;
    private readonly ITimer _timer;
    private bool _slow;
    private bool _over;

    public Call(ConnectionStatus status)
    {
      _status = status;
      _timer = status._clock.CreateTimer(_ => Slow(), null, SlowAfter, Timeout.InfiniteTimeSpan);
    }

    private void Slow()
    {
      lock (_status._gate)
      {
        if (_over)
          return;
        _slow = true;
        _status._slowCalls++;
      }

      _status.Notify();
    }

    public void Dispose()
    {
      bool wasSlow;
      lock (_status._gate)
      {
        if (_over)
          return;
        _over = true;
        wasSlow = _slow;
        if (wasSlow)
          _status._slowCalls--;
      }

      _timer.Dispose();
      if (wasSlow)
        _status.Notify();
    }
  }

  public void Dispose()
  {
    _gone.Cancel();
    lock (_gate)
    {
      _slowTimer?.Dispose();
      _retryTimer?.Dispose();
    }

    _http.Dispose();
    _gone.Dispose();
  }
}
