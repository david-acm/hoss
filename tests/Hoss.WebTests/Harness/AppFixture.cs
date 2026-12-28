using System.Globalization;
using Hoss.Testing;
using Alba;
using Hoss.Features.Bots;
using Hoss.Features.GetAppVersion;
using Hoss.Features.DealHand;
using Hoss.Features.FeedbackInbox;
using Hoss.Features.GetFeatures;
using Hoss.Features.LeaveGame;
using Hoss.Features.PlaceBid;
using Hoss.RateLimits;
using Hoss.Realtime;
using Hoss.Tables;
using Hoss.Web;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polecat;
using Testcontainers.MsSql;
using Wolverine;

namespace Hoss.WebTests.Harness;

/// <summary>One SQL Server container and one Alba host per test collection.</summary>
public sealed class AppFixture : IAsyncLifetime
{
  // Polecat uses the native json column type, which needs SQL Server 2025.
  private readonly MsSqlContainer _sql = new MsSqlBuilder(SqlServerImage.Name).Build();

  /// <summary>Every deal in the tests shuffles with this seed, so a dealt hand is the same on every run.</summary>
  public const int ShuffleSeed = 2026;

  private readonly SeededRandom _shuffle = new(ShuffleSeed);

  /// <summary>The feedback inbox's key in the tests (a test may switch the inbox off; each test starts with it on).</summary>
  public const string InboxKey = "inbox-key-of-the-tests-0123456789-abcdefghijklmnopqrstuvwxyz";

  /// <summary>The container's SQL Server, for a test that opens its own connection.</summary>
  public string ConnectionString => _sql.GetConnectionString();

  public IAlbaHost Host { get; private set; } = null!;

  /// <summary>What the realtime handler pushed, in place of the real hub context.</summary>
  public RecordingHubContext Hub { get; } = new();

  /// <summary>The seat tokens the arrange helpers hold; sent with their seats' requests.</summary>
  public SeatKeys Seats { get; } = new();

  /// <summary>Every log entry the host writes (alongside its normal providers).</summary>
  public CapturedLogs Logs { get; } = new();

  /// <summary>The lesson hold's clock (<see cref="LessonHolds"/>): it moves only when a test advances it.</summary>
  public FakeClock LessonClock { get; } = new();

  /// <summary>The tables' clock (<see cref="TablesInPlay"/>): it moves only when a test advances it, and between tests.</summary>
  public FakeClock TablesClock { get; } = new();

  /// <summary>The clock of the seats whose player is away (<see cref="AwaySeats"/>): it moves only when a test advances it.</summary>
  public FakeClock AwayClock { get; } = new();

  /// <summary>The rate limits' clock (<see cref="RequestBudget"/>): it moves only when a test advances it.</summary>
  public FakeClock LimitClock { get; } = new();

  /// <summary>The flags as configured below, put back before each test (a test may switch one).</summary>
  private IReadOnlyDictionary<string, bool> _flags = new Dictionary<string, bool>();

  public async Task InitializeAsync()
  {
    await _sql.StartAsync();
    var connectionString = _sql.GetConnectionString();

    Host = await AlbaHost.For<Program>(builder => builder
      // Feature flags from configuration, as without App Configuration (docs/feature-flags.md): one shipped feature
      // switched off, one new one switched on, the rest unset (their defaults).
      .UseSetting("FeatureManagement:Music", "false")
      .UseSetting("FeatureManagement:HardBot", "true")
      // The rate limits only log here, as in staging and dev: tests make many calls from one address. RateLimitsShould
      // switches them on.
      .UseSetting("FeatureManagement:RateLimits", "false")
      .UseSetting(HostApiAddress.Setting, "http://localhost/")   // the in-memory server listens on no address
      .UseSetting(AppVersionPolicy.RecommendedKey, "1.3.0")
      .UseSetting(AppVersionPolicy.MandatoryKey, "1.1.0")
      .ConfigureServices(services =>
    {
      services.ConfigurePolecat(opts => opts.Connection(connectionString));   // last Connection() wins
      services.DisableAllExternalWolverineTransports();
      services.AddSingleton<IHubContext<GameHub>>(Hub);                       // last registration wins
      services.AddSingleton<ILoggerProvider>(Logs);                            // one more provider
      services.AddSingleton(new Shuffler(_shuffle));                           // seeded, reseeded per test
      services.AddSingleton(Seats);                                            // so the Api helpers can reach it
      services.AddSingleton(Seats.Middleware());                               // sends the seats' tokens
      services.Configure<FeedbackInboxSettings>(inbox => inbox.InboxKey = InboxKey);
      services.AddSingleton(new LessonHolds(LessonClock));                      // last registration wins
      services.AddSingleton(new TablesInPlay(TablesClock));                     // last registration wins
      services.AddSingleton(new RequestBudget(LimitClock));                     // last registration wins
      services.AddSingleton(sp => new AwaySeats(sp.GetRequiredService<AwayTime>(), AwayClock,   // the same
        sp.GetRequiredService<AwayLeaver>().LeaveAsync, sp.GetRequiredService<AwayLeaver>().ComeBackAsync, default));
      services.Configure<BotSettings>(bots =>                                  // bots move at once
      {
        bots.MoveDelay = TimeSpan.Zero;
        bots.DealDelay = TimeSpan.Zero;
        bots.FirstBidDelay = TimeSpan.Zero;
        bots.RevealDelay = TimeSpan.Zero;
      });
    }));
    _flags = Host.Services.GetRequiredService<FeatureFlags>().All;
  }

  /// <summary>The table limits (docs/table-limits.md), as the owner sets them in App Configuration; each test starts with none.</summary>
  public void LimitTables(int? bots, int? friends)
  {
    var configuration = Host.Services.GetRequiredService<IConfiguration>();
    configuration[TableLimits.BotsKey] = bots?.ToString(CultureInfo.InvariantCulture);
    configuration[TableLimits.FriendsKey] = friends?.ToString(CultureInfo.InvariantCulture);
  }

  /// <summary>The time to answer a Hoss (docs/hoss-answer-time.md), as the owner sets it on the running host; each test starts with 0, no limit.</summary>
  public void LimitHossAnswers(int seconds) =>
    Host.Services.GetRequiredService<IConfiguration>()[HossAnswerTime.Key] = seconds.ToString(CultureInfo.InvariantCulture);

  public Task ResetAsync()
  {
    LimitHossAnswers(0);
    Hub.Clear();
    Seats.Clear();
    Logs.Clear();
    _shuffle.Reseed();
    LimitTables(null, null);
    TablesClock.Advance(TablesInPlay.IdleAfter);   // the last test's tables have gone quiet
    Host.Services.GetRequiredService<IOptions<FeedbackInboxSettings>>().Value.InboxKey = InboxKey;
    Host.Services.GetRequiredService<RequestBudget>().Clear();
    Host.Services.GetRequiredService<LiveConnections>().Clear();
    Host.Services.GetRequiredService<FeatureFlags>().Set(_flags);
    return Host.Services.GetRequiredService<IDocumentStore>().Advanced.ResetAllData();
  }

  public async Task DisposeAsync()
  {
    await Host.DisposeAsync();
    await _sql.DisposeAsync();
  }
}

[CollectionDefinition(nameof(IntegrationCollection))]
public sealed class IntegrationCollection : ICollectionFixture<AppFixture>;
