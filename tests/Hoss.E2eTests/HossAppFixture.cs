using Hoss.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Hoss.Features.Bots;
using Hoss.Features.DealHand;
using Hoss.Features.FeedbackInbox;
using Hoss.Features.GetFeatures;
using Microsoft.Extensions.Configuration.Memory;
using Hoss.Tables;
using Hoss.Ui.Theme;
using Hoss.Web;
using Microsoft.FeatureManagement;
using Polecat;
using Testcontainers.MsSql;

namespace Hoss.E2eTests;

/// <summary>
/// The real host on Kestrel (a random port) over a SQL Server 2025 container, plus one headless
/// Chromium. <c>PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH</c> points Playwright at an installed browser
/// (e.g. /usr/bin/microsoft-edge) where its own download is unavailable. <c>HOSS_BASE_URL</c> points the
/// tests at a Hoss that is already running (the deployed site, for CD's live smoke job): then no host and
/// no SQL container are started.
/// </summary>
public sealed class HossAppFixture : IAsyncLifetime
{
  public const string BaseUrlVariable = "HOSS_BASE_URL";

  private MsSqlContainer? _sql;
  private HostFactory? _factory;
  private IPlaywright? _playwright;

  /// <summary>The feedback inbox's key on the local host (a live site has its own, which the tests never know).</summary>
  public const string InboxKey = "e2e-inbox-key-0123456789-abcdefghijklmnopqrstuvwxyz";

  public string BaseUrl { get; private set; } = "";

  /// <summary>
  /// The season every page opens in: none by default, so a frame looks the same all year; <c>HOSS_E2E_SEASON</c>
  /// (christmas | none | calendar) changes it for a run, and <see cref="InSeason"/> for one test.
  /// </summary>
  public static readonly Season? DefaultSeason = Environment.GetEnvironmentVariable("HOSS_E2E_SEASON")?.Trim().ToLowerInvariant() switch
  {
    "christmas" => Season.Christmas,
    "calendar" => null,
    _ => Season.None,
  };

  /// <summary>Pages opened until the result is disposed show <paramref name="season"/> (the local host only).</summary>
  public IDisposable InSeason(Season season)
  {
    var calendar = _factory?.Services.GetRequiredService<SeasonCalendar>()
      ?? throw new InvalidOperationException("The season can only be forced on the local host.");
    calendar.Forced = season;
    return new Restore(() => calendar.Forced = DefaultSeason);
  }

  private readonly E2eFlags _flags = new();

  /// <summary>
  /// The flags' defaults as this host runs them: the rate limits off, as in staging and dev (every browser of the run
  /// calls from one address; the host's configuration says the same, see <see cref="HostFactory"/>).
  /// </summary>
  public static IReadOnlyDictionary<string, bool> HostDefaults { get; } =
    HossFeatures.Defaults.ToDictionary(d => d.Key, d => d.Key != HossFeatures.RateLimits && d.Value);

  /// <summary>
  /// Pages opened until the result is disposed see the named feature flags on (the local host only): set in the host's
  /// configuration and read into its flags at once, as the store's refresh would.
  /// </summary>
  public async Task<IDisposable> WithFlagsAsync(params string[] names)
  {
    var services = _factory?.Services ?? throw new InvalidOperationException("Flags can only be switched on the local host.");
    _flags.On(names);
    await ReadFlagsAsync(services);
    return new Restore(() =>
    {
      _flags.Clear();
      ReadFlagsAsync(services).GetAwaiter().GetResult();
    });
  }

  /// <summary>Reads the flags from the host's configuration, as its own refresh does every 30 s.</summary>
  public async Task<FeatureFlags> RefreshFlagsAsync()
  {
    var services = _factory?.Services ?? throw new InvalidOperationException("Only the local host's flags can be read again.");
    await ReadFlagsAsync(services);
    return services.GetRequiredService<FeatureFlags>();
  }

  private static async Task ReadFlagsAsync(IServiceProvider services) =>
    services.GetRequiredService<FeatureFlags>().Set(await FeatureFlagsSetup.ReadAsync(
      services.GetRequiredService<IFeatureManager>(), services.GetRequiredService<IFeatureDefinitionProvider>()));
  /// <summary>
  /// Pages opened until the result is disposed see the feature flags <paramref name="on"/> switched on (the local host
  /// only), as the owner would switch them in App Configuration (docs/feature-flags.md): set in the host's configuration
  /// (so the 30 s refresh keeps them) and in its flags at once. Disposing puts every flag back to its default.
  /// </summary>
  public IDisposable WithFlags(params string[] on)
  {
    var services = _factory?.Services ?? throw new InvalidOperationException("Flags can only be switched on the local host.");
    var config = (IConfigurationRoot)services.GetRequiredService<IConfiguration>();
    var flags = services.GetRequiredService<FeatureFlags>();
    var memory = config.Providers.OfType<MemoryConfigurationProvider>().Last();

    void Switch(IEnumerable<string> names, string? value)
    {
      foreach (var name in names)
        memory.Set($"FeatureManagement:{name}", value);
      config.Reload();   // Microsoft.FeatureManagement reads the section afresh
      flags.Set(HostDefaults.ToDictionary(d => d.Key, d => d.Value || (value is not null && names.Contains(d.Key))));
    }

    Switch(on, "true");
    return new Restore(() =>
    {
      foreach (var name in on)
        memory.Set($"FeatureManagement:{name}", null);
      config.Reload();
      flags.Set(HostDefaults);
    });
  }

  /// <summary>
  /// Feature flag <paramref name="name"/> (docs/feature-flags.md) is on until the result is disposed (the local host only):
  /// set in the host's <c>FeatureManagement</c> configuration, so its own refresh agrees, and in <see cref="FeatureFlags"/> at
  /// once, so the next page sees it.
  /// </summary>
  public IDisposable WithFeature(string name)
  {
    if (_factory is null)
      throw new InvalidOperationException("A feature flag can only be switched on the local host.");
    Switch(name, true);
    return new Restore(() => Switch(name, false));
  }

  private void Switch(string name, bool on)
  {
    _factory!.Switches.Set(name, on);
    var flags = _factory.Services.GetRequiredService<FeatureFlags>();
    flags.Set(flags.All.ToDictionary(f => f.Key, f => f.Key == name ? on : f.Value));
  }

  /// <summary>
  /// The table limits (docs/table-limits.md) until the result is disposed (the local host only), as the owner would set them in
  /// App Configuration: the next new table is judged by them. Afterwards there are none again.
  /// </summary>
  public IDisposable WithTableLimits(int bots, int friends)
  {
    var config = _factory?.Services.GetRequiredService<IConfiguration>()
      ?? throw new InvalidOperationException("Table limits can only be set on the local host.");
    config[TableLimits.BotsKey] = $"{bots}";
    config[TableLimits.FriendsKey] = $"{friends}";
    return new Restore(() => config[TableLimits.BotsKey] = config[TableLimits.FriendsKey] = null);
  }

  /// <summary>
  /// How long a player may be away (docs/away.md) until the result is disposed (the local host only), as the owner would set it in
  /// App Configuration. Off otherwise.
  /// </summary>
  public IDisposable WithAwaySeconds(int seconds)
  {
    var config = _factory?.Services.GetRequiredService<IConfiguration>()
      ?? throw new InvalidOperationException("The time a player may be away can only be set on the local host.");
    config[Hoss.Features.LeaveGame.AwayTime.Key] = $"{seconds}";
    return new Restore(() => config[Hoss.Features.LeaveGame.AwayTime.Key] = "0");
  }

  /// <summary>
  /// The server is asleep until the result is disposed (the local host only): what a page asks of it from here on gets no
  /// answer, as Azure holds the requests that wake it (docs/waiting.md).
  /// </summary>
  public IDisposable WithTheServerAsleep()
  {
    var server = _factory?.Sleeper ?? throw new InvalidOperationException("Only the local host can be put to sleep.");
    server.FallAsleep();
    return new Restore(server.WakeUp);
  }

  private sealed class Restore(Action undo) : IDisposable
  {
    public void Dispose() => undo();
  }

  /// <summary>The browser the tests open contexts and pages on (recording JS coverage with <c>HOSS_JS_COVERAGE</c>).</summary>
  public IBrowser Browser { get; private set; } = null!;

  private IBrowser? _browser;
  private readonly JsCoverage? _coverage = JsCoverage.FromEnvironment();

  /// <summary>An API client that sends each seat's token with that seat's calls (<see cref="SeatBook"/>).</summary>
  public HttpClient Api() => SeatBook.Client(BaseUrl);

  public async Task InitializeAsync()
  {
    var external = Environment.GetEnvironmentVariable(BaseUrlVariable);
    BaseUrl = string.IsNullOrWhiteSpace(external) ? await StartHostAsync() : external.Trim().TrimEnd('/');

    _playwright = await Playwright.CreateAsync();
    var executable = Environment.GetEnvironmentVariable("PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH");
    _browser = await _playwright.Chromium.LaunchAsync(new()
    {
      Headless = true,
      ExecutablePath = string.IsNullOrWhiteSpace(executable) ? null : executable,
    });
    Browser = _coverage?.Wrap(_browser) ?? _browser;
  }

  public async Task DisposeAsync()
  {
    if (_coverage is not null)
      await _coverage.FlushAsync();
    if (_browser is not null)
      await _browser.DisposeAsync();
    _playwright?.Dispose();
    if (_factory is not null)
      await _factory.DisposeAsync();
    if (_sql is not null)
      await _sql.DisposeAsync();
  }

  private async Task<string> StartHostAsync()
  {
    _sql = new MsSqlBuilder(SqlServerImage.Name).Build();
    await _sql.StartAsync();

    _factory = new HostFactory(_sql.GetConnectionString(), _flags);
    _factory.UseKestrel(0);
    _factory.StartServer();
    return _factory.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!
      .Addresses.First().Replace("[::]", "localhost").TrimEnd('/');
  }

  private sealed class HostFactory(string connectionString, E2eFlags flags) : WebApplicationFactory<Program>
  {
    public FlagSwitches Switches { get; } = new();

    public SleepingServer Sleeper { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
      builder.UseEnvironment("Development");
      // The rate limits only log here, as in staging and dev: every browser of the run calls from the same address.
      // Configuration, not UseSetting: the factory passes settings as command-line arguments, which JasperFx refuses.
      builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(
        new Dictionary<string, string?>
        {
          ["FeatureManagement:RateLimits"] = "false",
          [Hoss.Features.PlaceBid.HossAnswerTime.Key] = "0",   // no limit: the captures of an answer take longer
          [Hoss.Features.LeaveGame.AwayTime.Key] = "0",   // a test closes pages as it likes; AwayShould switches it on
        }));
      builder.ConfigureAppConfiguration((_, config) => config.Add(flags));   // last: a test's flags win (WithFlagsAsync)
      builder.ConfigureAppConfiguration(config => config.Add(Switches));   // WithFeature
      // Last, so it wins: where WithFlags switches flags on for a test.
      builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection());
      builder.ConfigureServices(services =>
      {
        services.ConfigurePolecat(opts => opts.Connection(connectionString));   // last Connection() wins
        services.Configure<FeedbackInboxSettings>(inbox => inbox.InboxKey = InboxKey);
        services.AddSingleton(new SeasonCalendar(TimeProvider.System) { Forced = DefaultSeason });   // InSeason forces one
        services.AddSingleton(new Hoss.Ui.Tips(webLink: new Uri("https://ko-fi.com/hoss")));   // TipJar web link in E2E (flag stays off by default)
        services.AddSingleton<HttpMessageHandler>(Sleeper);   // the pages' own calls (WithTheServerAsleep)
        services.AddSingleton(new Shuffler(new SeededDeck()));                   // one deck for every deal (#122)
        services.Configure<HostOptions>(host => host.ShutdownTimeout = TimeSpan.FromSeconds(2));   // not 30 s at the end
        services.Configure<BotSettings>(bots =>                                  // bots move quickly, still visibly
        {
          bots.MoveDelay = TimeSpan.FromMilliseconds(150);
          bots.DealDelay = TimeSpan.FromMilliseconds(500);
          bots.FirstBidDelay = TimeSpan.Zero;   // the page holds an early bid until its deal has landed
          bots.RevealDelay = TimeSpan.Zero;
        });
      });
    }
  }
}

/// <summary>The way from the pages to their server: open, or held while it is asleep (<see cref="HossAppFixture.WithTheServerAsleep"/>).</summary>
public sealed class SleepingServer() : DelegatingHandler(new HttpClientHandler())
{
  private volatile TaskCompletionSource _awake = Awake();

  public void FallAsleep() => _awake = new(TaskCreationOptions.RunContinuationsAsynchronously);

  public void WakeUp() => _awake.TrySetResult();

  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
  {
    await _awake.Task.WaitAsync(ct);
    return await base.SendAsync(request, ct);
  }

  private static TaskCompletionSource Awake()
  {
    var awake = new TaskCompletionSource();
    awake.SetResult();
    return awake;
  }
}

/// <summary>The E2E host's <c>FeatureManagement</c> switches (<see cref="HossAppFixture.WithFeature"/>), last of its configuration.</summary>
public sealed class FlagSwitches : ConfigurationProvider, IConfigurationSource
{
  public IConfigurationProvider Build(IConfigurationBuilder builder) => this;

  public void Set(string name, bool on)
  {
    Data[$"FeatureManagement:{name}"] = on ? "true" : "false";
    OnReload();
  }
}

[CollectionDefinition(nameof(E2eCollection))]
public sealed class E2eCollection : ICollectionFixture<HossAppFixture>;
