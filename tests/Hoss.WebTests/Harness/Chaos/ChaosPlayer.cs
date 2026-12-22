using System.Collections.Concurrent;
using Alba;
using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui;
using Hoss.Ui.Table;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// One person's circuit, driven against the chaos host: the <b>real</b> <see cref="GameSession"/> (its HTTP calls, 409
/// retry and version guard), the real <see cref="GameHubClient"/> on a real SignalR connection to the host's hub, and the
/// real <see cref="SeatMemory"/> over this browser's storage (<see cref="ChaosBrowser"/>). Every call runs on one
/// exclusive scheduler standing in for the circuit's synchronization context: two never run at once, but a call that
/// awaits (a command waiting on its response) lets a push in, the interleaving Blazor Server has. Pushes are dispatched
/// the way the Game page does it (<c>Hub.GameChanged += pushed =&gt; InvokeAsync(() =&gt; Session.OnPushAsync(pushed))</c>:
/// a re-read unless <see cref="GameSession.ApplyPushes"/> is set, as the <c>PushPayload</c> flag sets it, #405), and page
/// arrivals the way their <c>OnParametersSetAsync</c> does (load, remember the seat, connect, read once more).
/// Records each version the session showed, per mount (a mount ends when the session moves to another game).
/// </summary>
public sealed class ChaosPlayer : IAsyncDisposable
{
  private readonly HttpClient _http;
  private readonly TaskFactory _circuit = new(new ConcurrentExclusiveSchedulerPair().ExclusiveScheduler);
  private readonly ConcurrentQueue<(int Mount, long Version)> _shown = new();
  private readonly ConcurrentQueue<Exception> _pushFaults = new();
  private TaskCompletionSource _changed = NewSignal();
  private int _mount;
  private int _pushes;
  private int? _listening;

  public ChaosPlayer(string name, Func<IAlbaHost> server, ChaosBrowser? browser = null, ChaosOutage? outage = null)
  {
    Name = name;
    Browser = browser ?? new ChaosBrowser();
    Http = new ClientHttpFaults(new ChaosIngress(server, outage));
    _http = new HttpClient(Http) { BaseAddress = ChaosIngress.BaseAddress };
    Session = new GameSession(_http) { Name = name };
    Hub = new ChaosHubClient(server, HubLog, outage);
    Memory = new SeatMemory(Browser);
    Session.Changed += OnSessionChanged;
    Hub.GameChanged += OnPushAsync;
  }

  public string Name { get; }

  /// <summary>This browser's storage (what <see cref="SeatMemory"/> keeps); hand it to a new player to reload the page.</summary>
  public ChaosBrowser Browser { get; }

  /// <summary>Faults on this player's own HTTP calls, and the status of each.</summary>
  public ClientHttpFaults Http { get; }

  public GameSession Session { get; }

  public GameHubClient Hub { get; }

  public SeatMemory Memory { get; }

  /// <summary>What the hub client logged (a failed connect is logged, then the page has no live updates).</summary>
  public ChaosClientLog HubLog { get; } = new();

  public int? PlayerId => Session.PlayerId;

  /// <summary>The table as this player's page shows it right now (null before the first read).</summary>
  public TableView? View => Session.Game is { } game ? TableView.For(game, Session.PlayerId) : null;

  /// <summary>Every version the session showed, with its mount, in order.</summary>
  public IReadOnlyList<(int Mount, long Version)> Shown => [.. _shown];

  /// <summary>Pushes this player received (each dispatched as a re-read).</summary>
  public int PushesReceived => Volatile.Read(ref _pushes);

  /// <summary>Exceptions a push's dispatch raised (the page's handler would surface them to SignalR's log).</summary>
  public IReadOnlyList<Exception> PushFaults => [.. _pushFaults];

  /// <summary>Waits (on this player's own dispatches, within the convergence window) until it has received <paramref name="count"/> pushes.</summary>
  public async Task WaitForPushesAsync(int count)
  {
    using var window = new CancellationTokenSource(SteadyState.ConvergenceWindow);
    while (true)
    {
      var changed = NextChangeAsync(window.Token);
      if (PushesReceived >= count)
        return;
      try
      {
        await changed;
      }
      catch (OperationCanceledException) when (window.IsCancellationRequested)
      {
        PushesReceived.Should().BeGreaterThanOrEqualTo(count, $"{Name} receives the pushes within the convergence window");
        return;
      }
    }
  }

  /// <summary>Completes the next time this player's session changes or a push is dispatched.</summary>
  public Task NextChangeAsync(CancellationToken ct) => Volatile.Read(ref _changed).Task.WaitAsync(ct);

  // --- What the pages do. ---

  /// <summary>The landing page's create, then the lobby opening. Returns the game code.</summary>
  public async Task<int> CreateGameAsync()
  {
    var gameId = await OnCircuit(() => Session.CreateGameAsync()) ?? throw new InvalidOperationException($"{Name} could not create a game: {Session.Error}");
    await OpenAsync(gameId);
    return gameId;
  }

  /// <summary>The landing page's PLAY WITH BOTS, then the table. Returns the game code.</summary>
  public async Task<int> PlayWithBotsAsync(BotLevel level)
  {
    var gameId = await OnCircuit(() => Session.PlayWithBotsAsync(level)) ?? throw new InvalidOperationException($"{Name} could not start a bot game: {Session.Error}");
    await OnCircuit(() => RememberAsync(gameId));
    await OpenAsync(gameId, Session.PlayerId);
    return gameId;
  }

  /// <summary>
  /// Arriving at <c>/games/{id}</c> (or <c>/play</c>) as <paramref name="playerId"/>: load the game with the remembered
  /// token, remember the seat, and on the first arrival at this game connect the hub and read once more.
  /// </summary>
  public Task OpenAsync(int gameId, int? playerId = null) => OnCircuit(async () =>
  {
    if (Session.GameId != gameId)
      Interlocked.Increment(ref _mount);
    await Session.LoadAsync(gameId, playerId, await Memory.TokenForAsync(gameId, playerId));
    await RememberAsync(gameId);
    if (_listening != gameId)
    {
      _listening = gameId;
      await Hub.ConnectAsync(gameId);
      await Session.RefreshAsync();
    }
  });

  /// <summary>Arriving at a seat someone else joined for this browser (an arrange helper): keep its token, then open.</summary>
  public async Task TakeSeatAsync(int gameId, int playerId, string? token)
  {
    await OnCircuit(() => Memory.RememberAsync(gameId, playerId, Name, token));
    await OpenAsync(gameId, playerId);
  }

  /// <summary>The lobby's join: sit down on <paramref name="team"/>, remember the seat, then the page moves to <c>?playerId=</c>.</summary>
  public async Task<int> SitDownAsync(Team team)
  {
    var gameId = Session.GameId ?? throw new InvalidOperationException($"{Name} has no game open.");
    var playerId = await OnCircuit(async () =>
    {
      var id = await Session.JoinAsync(team);
      await RememberAsync(gameId);
      return id;
    }) ?? throw new InvalidOperationException($"{Name} could not sit down: {Session.Error}");
    await OpenAsync(gameId, playerId);
    return playerId;
  }

  public Task ReadyAsync() => OnCircuit(() => Session.ReadyAsync());
  public Task<bool> AddBotAsync(Team team, BotLevel level) => OnCircuit(() => Session.AddBotAsync(team, level));
  public Task DealAsync() => OnCircuit(() => Session.DealAsync());
  public Task<bool> BidAsync(Bid bid) => OnCircuit(() => Session.PlaceBidAsync(bid));
  public Task<bool> NameTrumpAsync(Suit suit) => OnCircuit(() => Session.SelectTrumpAsync(suit));
  public Task<bool> AskPartnerAsync(PartnerAsk ask, Card? discard) => OnCircuit(() => Session.AskPartnerCardAsync(ask, discard));
  public Task<bool> GiveAsync(Card card) => OnCircuit(() => Session.GivePartnerCardAsync(card));
  public Task<bool> PlayAsync(Card card) => OnCircuit(() => Session.PlayCardAsync(card));
  public Task<bool> LeaveAsync() => OnCircuit(() => Session.LeaveAsync());
  public Task<bool> ReturnAsync() => OnCircuit(() => Session.ReturnToSeatAsync());
  public Task<bool> ReplaceWithBotAsync(int seat, BotLevel level) => OnCircuit(() => Session.ReplaceWithBotAsync(seat, level));
  public Task<int?> RematchAsync() => OnCircuit(() => Session.RematchAsync());

  /// <summary>A re-read, as after a hub reconnect or a push.</summary>
  public Task RefreshAsync() => OnCircuit(() => Session.RefreshAsync());

  /// <summary>
  /// Whether the table waits on this player and their page offers a legal way to answer: the deal, a legal bid, naming
  /// trump, their side of the swap, or a playable card.
  /// </summary>
  public bool HasLegalMove => View is { } v && v.IsMyMove && v.Stage switch
  {
    GameStage.ReadyToDeal => v.IsDealer,
    GameStage.Bidding => v.LegalBids.Count > 0,
    GameStage.SelectingTrump => v.NamesTrump,
    GameStage.Exchanging => v.IsAskingPartner || (v.IsGivingCard && v.Hand.Count > 0),
    GameStage.Playing => v.Playable.Count > 0,
    _ => false,
  };

  /// <summary>
  /// Makes this player's move from what the page shows, deterministically: deal; pass when allowed, else the lowest
  /// legal bid; name the suit they hold most of; skip the swap, or give the suggested card; play the first playable card
  /// in hand order. Returns a description of the move, or null when it is not this player's move.
  /// </summary>
  public async Task<string?> MoveAsync()
  {
    if (!HasLegalMove || View is not { } v)
      return null;

    switch (v.Stage)
    {
      case GameStage.ReadyToDeal:
        await DealAsync();
        return "deal";
      case GameStage.Bidding:
        var bid = v.LegalBids.Contains(Bid.Pass) ? Bid.Pass : v.LegalBids.Min();
        await BidAsync(bid);
        return $"bid {bid}";
      case GameStage.SelectingTrump:
        var suit = Enum.GetValues<Suit>().MaxBy(s => v.Hand.Count(c => c.Suit == s));
        await NameTrumpAsync(suit);
        return $"trump {suit}";
      case GameStage.Exchanging when v.IsAskingPartner:
        await AskPartnerAsync(new PartnerAsk(PartnerCardRequest.Skip, null), null);
        return "skip the swap";
      case GameStage.Exchanging:
        var gift = v.SuggestedGift ?? v.Hand[0];
        await GiveAsync(gift);
        return $"give {gift}";
      default:
        var card = v.Hand.First(v.Playable.Contains);
        await PlayAsync(card);
        return $"play {card}";
    }
  }

  /// <summary>Runs <paramref name="work"/> on this player's circuit, as the renderer would.</summary>
  public Task OnCircuit(Func<Task> work) => _circuit.StartNew(work).Unwrap();

  public Task<T> OnCircuit<T>(Func<Task<T>> work) => _circuit.StartNew(work).Unwrap();

  private Task RememberAsync(int gameId) =>
    Session.Me is { } me ? Memory.RememberAsync(gameId, me.PlayerId, me.Name, Session.Token) : Task.CompletedTask;

  // The Game page's OnGameChangedAsync: InvokeAsync(() => Session.OnPushAsync(pushed)).
  private async Task OnPushAsync(GameResponse? pushed)
  {
    Interlocked.Increment(ref _pushes);
    try
    {
      await OnCircuit(() => Session.OnPushAsync(pushed));
    }
    catch (Exception ex)
    {
      _pushFaults.Enqueue(ex);
      throw;
    }
    finally
    {
      Signal();
    }
  }

  private void OnSessionChanged()
  {
    if (Session.Game is { } game)
      _shown.Enqueue((Volatile.Read(ref _mount), game.Version));
    Signal();
  }

  private void Signal() => Interlocked.Exchange(ref _changed, NewSignal()).TrySetResult();

  private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

  public async ValueTask DisposeAsync()
  {
    Hub.GameChanged -= OnPushAsync;
    Session.Changed -= OnSessionChanged;
    try
    {
      await Hub.DisposeAsync();
    }
    finally
    {
      _http.Dispose();
    }
  }
}

/// <summary>
/// The real <see cref="GameHubClient"/>, its connection handed to the in-memory host through <see cref="ChaosIngress"/>
/// (the client's transport hook), retrying on a short beat. Long polling: the in-memory test server has no WebSockets.
/// </summary>
public sealed class ChaosHubClient(Func<IAlbaHost> server, ILogger<GameHubClient> log, ChaosOutage? outage = null) : GameHubClient(new ChaosNavigation(), log)
{
  protected override void ConfigureConnection(HttpConnectionOptions options)
  {
    options.HttpMessageHandlerFactory = _ => new ChaosIngress(server, outage);
    options.Transports = HttpTransportType.LongPolling;
  }

  /// <summary>Reconnects (and retries a failed rejoin) at once, a short beat apart, so no experiment waits on SignalR's 2-30 s schedule.</summary>
  protected override TimeSpan RetryDelay(int retry) => TimeSpan.FromMilliseconds(50);
}

/// <summary>The circuit's <see cref="NavigationManager"/>: the app at <see cref="ChaosIngress.BaseAddress"/>.</summary>
public sealed class ChaosNavigation : NavigationManager
{
  public ChaosNavigation() => Initialize(ChaosIngress.BaseAddress.ToString(), ChaosIngress.BaseAddress.ToString());

  protected override void NavigateToCore(string uri, bool forceLoad) => Uri = ToAbsoluteUri(uri).ToString();
}

/// <summary>
/// One browser's <c>localStorage</c>, as the JS interop <see cref="SeatMemory"/> calls sees it. Hand the same browser to a
/// new <see cref="ChaosPlayer"/> to model a reload (a new circuit, the same remembered seat).
/// </summary>
public sealed class ChaosBrowser : IJSRuntime
{
  private readonly ConcurrentDictionary<string, string> _storage = new();

  public string? this[string key] => _storage.GetValueOrDefault(key);

  public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

  public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
  {
    switch (identifier)
    {
      case "localStorage.getItem":
        return new((TValue)(object?)_storage.GetValueOrDefault((string)args![0]!)!);
      case "localStorage.setItem":
        _storage[(string)args![0]!] = (string)args[1]!;
        return new(default(TValue)!);
      case "localStorage.removeItem":
        _storage.TryRemove((string)args![0]!, out _);
        return new(default(TValue)!);
      default:
        throw new JSException($"The chaos browser has no {identifier}.");
    }
  }
}

/// <summary>A logger that keeps what one client component logged (level and message).</summary>
public sealed class ChaosClientLog : ILogger<GameHubClient>
{
  private readonly ConcurrentQueue<(LogLevel Level, string Message)> _entries = new();

  public IReadOnlyList<(LogLevel Level, string Message)> Entries => [.. _entries];

  public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

  public bool IsEnabled(LogLevel logLevel) => true;

  public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
    _entries.Enqueue((logLevel, formatter(state, exception)));
}
