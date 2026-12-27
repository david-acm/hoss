using Hoss.Testing;
using Alba;
using Hoss.Features.Bots;
using Hoss.Features.DealHand;
using Hoss.Features.PlaceBid;
using Hoss.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polecat;
using Testcontainers.MsSql;
using Wolverine;
using Wolverine.Runtime;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// The chaos host (#90): the real <c>Program</c>, as every integration test boots it, on its own SQL Server 2025 container
/// (the <c>hoss</c> schema, as in production), with the <b>real</b> SignalR hub behind <see cref="ChaosHubContext"/> (not
/// the recording fake) and the in-process fault seams. The seams are registered here and nowhere else; production never
/// references them (<c>ChaosIsolationShould</c>). The seams' state lives in this fixture, so it outlives a restart: every
/// host the fixture starts consults the same <see cref="Pushes"/>, <see cref="Notifications"/>, <see cref="Bots"/>,
/// <see cref="Commits"/> and <see cref="Loads"/>. Bots move at once unless a test makes them think (<see cref="BotsThink"/>).
/// </summary>
public sealed class ChaosAppFixture : IAsyncLifetime
{
  private readonly MsSqlContainer _sql = new MsSqlBuilder(SqlServerImage.Name).Build();
  private readonly List<IAlbaHost> _instances = [];
  private string _connectionString = "";
  private TimeSpan _botDelay = TimeSpan.Zero;
  private TimeSpan _dealDelay = TimeSpan.Zero;

  /// <summary>The container's SQL Server, for a test that opens its own connection or starts another server on it.</summary>
  public string ConnectionString => _connectionString;

  /// <summary>The host the players' ingress reaches (the one <see cref="RestartAsync"/> and <see cref="KillAsync"/> replace).</summary>
  public IAlbaHost Host { get; private set; } = null!;

  public ChaosHubFaults Pushes { get; } = new();
  public ChaosNotificationGates Notifications { get; } = new();
  public ChaosBotGates Bots { get; } = new();
  public ChaosCommitFaults Commits { get; } = new();
  public ChaosLoadFaults Loads { get; } = new();
  public ChaosHubJoins Joins { get; } = new();

  /// <summary>The deals' randomness: the tests' seeded stream, or a deck keyed by a run's seed (<see cref="ChaosDeals.KeyBy"/>).</summary>
  public ChaosDeals Deals { get; } = new();

  /// <summary>The app unreachable through <see cref="Current"/> (players' HTTP and hub traffic) while an outage is on.</summary>
  public ChaosOutage Outage { get; } = new();

  /// <summary>Every API call's final status, on every host (the "no 5xx" check).</summary>
  public ChaosResponses Responses { get; } = new();

  public SeatKeys Seats { get; } = new();
  public CapturedLogs Logs { get; } = new();

  /// <summary>How many hosts this fixture has started (a restart, a kill's replacement and a second instance each count).</summary>
  public int HostsStarted { get; private set; }

  /// <summary>
  /// An ingress to whichever host is current (<see cref="Host"/>), now and after a restart; refused while an
  /// <see cref="Outage"/> is on. While the app scales from zero (<see cref="ScaleToZeroAsync"/>) a request waits for the
  /// new host to start, as the platform's ingress holds it.
  /// </summary>
  public Func<IAlbaHost> Current => () =>
    Outage.IsOn ? throw new ChaosOutageException() : _starting is { } starting ? starting.GetAwaiter().GetResult() : Host;

  private Task<IAlbaHost>? _starting;
  private TaskCompletionSource<IAlbaHost>? _waking;
  private Task<IAlbaHost>? _coldStart;

  /// <summary>Whether the SQL Server container is paused (<see cref="PauseDatabaseAsync"/>).</summary>
  public bool DatabasePaused { get; private set; }

  /// <summary>
  /// Freezes the SQL Server container (<c>docker pause</c>): what an auto-paused serverless database looks like from the
  /// app, closer than a stopped one. Connections and queries are not refused, they hang, until the client's own timeout
  /// (Connect Timeout for a new connection, the command timeout for a query) or <see cref="UnpauseDatabaseAsync"/>.
  /// The container keeps its port, so the app's connection string still holds. <see cref="ResetAsync"/> unpauses it.
  /// </summary>
  public async Task PauseDatabaseAsync()
  {
    await _sql.PauseAsync();
    DatabasePaused = true;
  }

  public async Task UnpauseDatabaseAsync()
  {
    if (!DatabasePaused)
      return;
    await _sql.UnpauseAsync();
    DatabasePaused = false;
  }

  /// <summary>
  /// The app scaled to zero after an idle spell: the host stops gracefully (while the database still answers, as in
  /// production, where the database pauses only once the app has gone). Requests through <see cref="Current"/> then
  /// wait for <see cref="StartFromZero"/>, as Container Apps holds them while it starts a replica.
  /// </summary>
  public async Task ScaleToZeroAsync()
  {
    var waking = new TaskCompletionSource<IAlbaHost>(TaskCreationOptions.RunContinuationsAsynchronously);
    _waking = waking;
    _coldStart = null;
    _starting = waking.Task;
    await Host.DisposeAsync();
  }

  /// <summary>
  /// Stops the host and gives the next one (<see cref="StartFromZero"/>) an empty database of its own on the same SQL
  /// Server, so that another server can make the tables there first (<see cref="PreviousServer"/>). Disposing the result
  /// stops that host too; the next <see cref="ResetAsync"/> starts one on the fixture's own database again.
  /// </summary>
  public async Task<IAsyncDisposable> EmptyDatabaseAsync()
  {
    await ScaleToZeroAsync();
    var own = _connectionString;
    var name = $"empty{HostsStarted}";
    await using (var connection = new Microsoft.Data.SqlClient.SqlConnection(own))
    {
      await connection.OpenAsync();
      await using var create = new Microsoft.Data.SqlClient.SqlCommand($"CREATE DATABASE {name}", connection);
      await create.ExecuteNonQueryAsync();
    }

    _connectionString = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(own) { InitialCatalog = name }.ConnectionString;
    return new OwnDatabase(async () =>
    {
      if (_starting is null)
        await ScaleToZeroAsync();
      _connectionString = own;
    });
  }

  private sealed class OwnDatabase(Func<Task> goBack) : IAsyncDisposable
  {
    public ValueTask DisposeAsync() => new(goBack());
  }

  /// <summary>
  /// A request woke the app: a new host starts in the background (returned; it faults if the start fails) and every
  /// request held since <see cref="ScaleToZeroAsync"/> goes through once it has started. With the database paused, the
  /// start waits on it (the schema is applied, and Wolverine's node registers, before the host listens).
  /// </summary>
  public Task<IAlbaHost> StartFromZero()
  {
    var waking = _waking ?? throw new InvalidOperationException("The app is not at zero: ScaleToZeroAsync first.");
    var starting = Task.Run(async () =>
    {
      try
      {
        Host = await StartHostAsync();
        _starting = null;
        waking.TrySetResult(Host);
      }
      catch (Exception ex)
      {
        waking.TrySetException(ex);
        throw;
      }

      return Host;
    });
    _coldStart = starting;
    return starting;
  }

  public async Task InitializeAsync()
  {
    await _sql.StartAsync();
    _connectionString = AsInProduction(_sql.GetConnectionString());
    Host = await StartHostAsync();
  }

  /// <summary>
  /// A second instance of the app on the same database and schema, with no SignalR backplane: what runs while two
  /// revisions overlap. It has the same seams (they are keyed by game), its own hub, its own Wolverine node and in-memory
  /// queues. Disposed by the next <see cref="ResetAsync"/>.
  /// </summary>
  public async Task<IAlbaHost> StartSecondInstanceAsync()
  {
    var host = await StartHostAsync();
    _instances.Add(host);
    return host;
  }

  /// <summary>A deploy: stops the host gracefully (Wolverine drains and releases what it owns) and starts a new one on the same database.</summary>
  public async Task RestartAsync()
  {
    await Host.DisposeAsync();
    Host = await StartHostAsync();
  }

  /// <summary>
  /// As close to a crash as one process allows: Wolverine is told to stop in its <c>Quick</c> mode (no draining of its
  /// queues, no store drain, no release of the envelopes and agents this node owns, its node record left behind), then
  /// the host is disposed and a new one started on the same database. What it does <b>not</b> simulate: ASP.NET and
  /// Polecat still shut down in order, <c>finally</c> blocks run, and handlers still running see their token cancelled
  /// rather than vanishing mid-instruction; in-memory work is lost exactly as in a crash.
  /// </summary>
  public async Task KillAsync()
  {
    if (Host.Services.GetRequiredService<IWolverineRuntime>() is WolverineRuntime runtime)
      runtime.StopMode = StopMode.Quick;
    await Host.DisposeAsync();
    Host = await StartHostAsync();
  }

  /// <summary>
  /// Bots wait <paramref name="delay"/> before every move and deal (0 by default; a long one, a day, holds them until
  /// their host stops; not <see cref="Timeout.InfiniteTimeSpan"/>, which is negative, so the driver would not wait at
  /// all). Applies to the running hosts and to every host started later, until the next <see cref="ResetAsync"/>. <paramref name="deal"/>, when given, is the deal after a scored hand's delay instead
  /// (<see cref="BotSettings.DealDelay"/>), so a hand can be played out at once and the next deal held.
  /// </summary>
  public void BotsThink(TimeSpan delay, TimeSpan? deal = null)
  {
    _botDelay = delay;
    _dealDelay = deal ?? delay;
    foreach (var host in Hosts())
      Apply(host.Services.GetRequiredService<IOptions<BotSettings>>().Value);
  }

  public async Task ResetAsync()
  {
    await UnpauseDatabaseAsync();
    if (_waking is { } waking && _coldStart is not { IsCompletedSuccessfully: true })   // left at zero, or a start that failed
    {
      if (_coldStart is { } failed)
        await failed.ContinueWith(_ => { }, TaskScheduler.Default);
      if (_coldStart is not { IsCompletedSuccessfully: true })
      {
        Host = await StartHostAsync();
        waking.TrySetResult(Host);
      }
    }
    _waking = null;
    _starting = null;
    _coldStart = null;
    foreach (var instance in _instances)
      await instance.DisposeAsync();
    _instances.Clear();
    // #294: the previous experiment can leave a bot turn at its gate (ExploreShould's teardown stops the bots with a turn
    // still waiting there). Clearing the gates lets it go, and if it commits while Polecat's ResetAllData is between
    // deleting the snapshots and deleting the events, its inline snapshot is built without the game's GameCreated and
    // stored with null players, and the GameChanged handlers that reload it dead-letter. So from here every bot turn
    // that reaches its gate is dropped, the gates and held commits are let go, and the turns already playing finish
    // before anything is deleted. Dropping stays on until the stored envelopes are cleared too.
    Bots.Dropping = true;
    Pushes.Clear();
    Notifications.Clear();
    Bots.Clear();
    Commits.Clear();
    Loads.Clear();
    Joins.Clear();
    Outage.Clear();
    BotsThink(TimeSpan.Zero);
    Responses.Clear();
    Seats.Clear();
    Logs.Clear();
    Deals.Reset();
    try
    {
      await Bots.WaitUntilIdleAsync(DrainPatience);
      await Host.Services.GetRequiredService<IDocumentStore>().Advanced.ResetAllData();
      await Host.Services.GetRequiredService<IWolverineRuntime>().Storage.Admin.ClearAllAsync();   // envelopes and dead letters
    }
    finally
    {
      Bots.Dropping = false;
    }
  }

  /// <summary>How long a reset waits for the bot turns already playing to finish before it deletes the data (#294).</summary>
  private static readonly TimeSpan DrainPatience = TimeSpan.FromSeconds(30);

  public async Task DisposeAsync()
  {
    await UnpauseDatabaseAsync();
    if (_waking is { } waking && _coldStart is not { IsCompletedSuccessfully: true })   // left at zero, or a start that failed
    {
      if (_coldStart is { } failed)
        await failed.ContinueWith(_ => { }, TaskScheduler.Default);
      if (_coldStart is not { IsCompletedSuccessfully: true })
      {
        Host = await StartHostAsync();
        waking.TrySetResult(Host);
      }
    }
    _waking = null;
    _starting = null;
    _coldStart = null;
    foreach (var instance in _instances)
      await instance.DisposeAsync();
    await Host.DisposeAsync();
    await _sql.DisposeAsync();
  }

  /// <summary>
  /// The container's connection string with production's connection settings (infra/modules/workload.bicep): the
  /// 90 s connect timeout that rides out a resuming database, and no pool blocking period. SqlClient's default
  /// (<c>Auto</c>) never blocks for an Azure SQL endpoint but does for 127.0.0.1, where one failed open would fail every
  /// open for the next 5 s or more; without this a paused container would test a pool production never has.
  /// </summary>
  private static string AsInProduction(string connectionString) =>
    new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connectionString)
    {
      ConnectTimeout = 90,
      PoolBlockingPeriod = Microsoft.Data.SqlClient.PoolBlockingPeriod.NeverBlock,
    }.ConnectionString;

  private IEnumerable<IAlbaHost> Hosts() => [Host, .. _instances];

  private void Apply(BotSettings bots)
  {
    bots.MoveDelay = _botDelay;
    bots.DealDelay = _dealDelay;
    bots.FirstBidDelay = TimeSpan.Zero;   // the first bid of a hand waits the move delay, like any move
    bots.RevealDelay = TimeSpan.Zero;
  }

  /// <summary>
  /// Starts a host and returns once its bot recovery (#92) has sent the turns due at start, so an experiment that goes on
  /// to make a bot due knows the start's sweep is behind it, not racing it.
  /// </summary>
  private async Task<IAlbaHost> StartHostAsync()
  {
    HostsStarted++;
    var earlier = Logs.All.Where(IsRecovery).ToHashSet<object>(ReferenceEqualityComparer.Instance);
    var host = await StartAsync();
    (await Logs.WaitForAsync(e => IsRecovery(e) && !earlier.Contains(e), ChaosHold.Patience)).Should().NotBeEmpty("the new host's bot recovery ran");
    return host;
  }

  private static bool IsRecovery(LogEntry entry) => entry.Category == typeof(BotRecovery).FullName;

  private async Task<IAlbaHost> StartAsync()
  {
    // The rate limits only log here, as in staging and dev: every chaos player calls from the same address.
    return await AlbaHost.For<Program>(builder => builder.UseSetting("FeatureManagement:RateLimits", "false")
      .UseSetting(HossAnswerTime.Key, "0")   // no limit: an experiment answers a Hoss when it does
      .ConfigureServices(services =>
    {
      services.ConfigurePolecat(opts => opts.Connection(_connectionString));   // last Connection() wins
      services.DisableAllExternalWolverineTransports();
      services.AddSingleton<ILoggerProvider>(Logs);
      services.AddSingleton(new Shuffler(Deals));
      services.AddSingleton(Responses.Middleware());                            // outermost: sees the final status
      services.AddSingleton(Seats);
      services.AddSingleton(Seats.Middleware());
      services.Configure<BotSettings>(Apply);

      // The seams. The real hub context is replaced by the chaos one over the real hub's lifetime manager.
      services.AddSingleton(Pushes);
      services.AddSingleton<IHubContext<GameHub>, ChaosHubContext>();
      services.AddSingleton(Notifications);
      services.AddSingleton(Bots);
      services.AddSingleton(Loads);
      services.AddSingleton(Loads.ReadMiddleware());
      services.ConfigurePolecat(opts =>
      {
        opts.Listeners.Add(Commits);
        opts.Listeners.Add(Deals);
        opts.Logger = Loads.StoreLogger(opts.Logger);
      });
      services.Configure<HubOptions>(opts => opts.AddFilter(Joins.Filter));
      services.ConfigureWolverine(opts =>
      {
        opts.Policies.AddMiddleware(typeof(ChaosPushMiddleware), ChaosPushMiddleware.AppliesTo);
        opts.Policies.AddMiddleware(typeof(ChaosBotDriverMiddleware), ChaosBotDriverMiddleware.AppliesTo);
        opts.Policies.AddMiddleware(typeof(ChaosBotTurnMiddleware), ChaosBotTurnMiddleware.AppliesTo);
      });
    }));
  }
}

[CollectionDefinition(nameof(ChaosCollection))]
public sealed class ChaosCollection : ICollectionFixture<ChaosAppFixture>;
