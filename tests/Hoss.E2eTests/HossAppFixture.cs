using Hoss.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Hoss.Features.Bots;
using Hoss.Features.DealHand;
using Hoss.Features.FeedbackInbox;
using Hoss.Features.GetFeatures;
using Microsoft.Extensions.Configuration;
using Hoss.Ui.Theme;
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

  private sealed class Restore(Action undo) : IDisposable
  {
    public void Dispose() => undo();
  }

  /// <summary>
  /// Pages see the flags named in <paramref name="names"/> switched on until the result is disposed (the local host only;
  /// docs/feature-flags.md). Set in the host's configuration, as <c>FeatureManagement:&lt;Name&gt;</c>, so the host's
  /// 30-second refresh keeps them, and on its <see cref="FeatureFlags"/> at once, so an open page follows without waiting.
  /// </summary>
  public IDisposable FlagsOn(params string[] names)
  {
    var flags = _factory?.Services.GetRequiredService<FeatureFlags>()
      ?? throw new InvalidOperationException("Flags can only be switched on the local host.");
    _flagSource.Set(names);
    flags.Set(names.ToDictionary(n => n, _ => true));
    return new Restore(() =>
    {
      _flagSource.Set([]);
      flags.Set(HossFeatures.Defaults);
    });
  }

  private readonly FlagOverrides _flagSource = new();

  /// <summary>The E2E host's <c>FeatureManagement</c> section, switched by <see cref="FlagsOn"/>.</summary>
  private sealed class FlagOverrides : ConfigurationProvider, IConfigurationSource
  {
    public IConfigurationProvider Build(IConfigurationBuilder builder) => this;

    public void Set(IEnumerable<string> on)
    {
      Data.Clear();
      foreach (var name in on)
        Data[$"FeatureManagement:{name}"] = "true";
      OnReload();
    }
  }

  public IBrowser Browser { get; private set; } = null!;

  /// <summary>An API client that sends each seat's token with that seat's calls (<see cref="SeatBook"/>).</summary>
  public HttpClient Api() => SeatBook.Client(BaseUrl);

  public async Task InitializeAsync()
  {
    var external = Environment.GetEnvironmentVariable(BaseUrlVariable);
    BaseUrl = string.IsNullOrWhiteSpace(external) ? await StartHostAsync() : external.Trim().TrimEnd('/');

    _playwright = await Playwright.CreateAsync();
    var executable = Environment.GetEnvironmentVariable("PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH");
    Browser = await _playwright.Chromium.LaunchAsync(new()
    {
      Headless = true,
      ExecutablePath = string.IsNullOrWhiteSpace(executable) ? null : executable,
    });
  }

  public async Task DisposeAsync()
  {
    if (Browser is not null)
      await Browser.DisposeAsync();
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

    _factory = new HostFactory(_sql.GetConnectionString(), _flagSource);
    _factory.UseKestrel(0);
    _factory.StartServer();
    return _factory.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!
      .Addresses.First().Replace("[::]", "localhost").TrimEnd('/');
  }

  private sealed class HostFactory(string connectionString, IConfigurationSource flags) : WebApplicationFactory<Program>
  {
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
      builder.UseEnvironment("Development");
      builder.ConfigureAppConfiguration(config => config.Add(flags));   // FlagsOn switches flags here
      builder.ConfigureServices(services =>
      {
        services.ConfigurePolecat(opts => opts.Connection(connectionString));   // last Connection() wins
        services.Configure<FeedbackInboxSettings>(inbox => inbox.InboxKey = InboxKey);
        services.AddSingleton(new SeasonCalendar(TimeProvider.System) { Forced = DefaultSeason });   // InSeason forces one
        services.AddSingleton(new Shuffler(new SeededDeck()));                   // one deck for every deal (#122)
        services.Configure<HostOptions>(host => host.ShutdownTimeout = TimeSpan.FromSeconds(2));   // not 30 s at the end
        services.Configure<BotSettings>(bots =>                                  // bots move quickly, still visibly
        {
          bots.MoveDelay = TimeSpan.FromMilliseconds(150);
          bots.DealDelay = TimeSpan.FromMilliseconds(500);
        });
      });
    }
  }
}

[CollectionDefinition(nameof(E2eCollection))]
public sealed class E2eCollection : ICollectionFixture<HossAppFixture>;
