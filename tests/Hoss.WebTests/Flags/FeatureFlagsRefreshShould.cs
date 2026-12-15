using Hoss.Features.GetFeatures;
using Hoss.Web;
using Hoss.WebTests.Harness;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.AzureAppConfiguration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.FeatureManagement;

namespace Hoss.WebTests.Flags;

/// <summary>
/// The host's flags stay current (docs/feature-flags.md): read before anything is served, then on every poll, after the
/// store has been asked for changes; a read that fails keeps the flags as they were. The clock is a fake, the store a
/// counting refresher, the flags the real Microsoft.FeatureManagement over in-memory configuration.
/// </summary>
public sealed class FeatureFlagsRefreshShould : IAsyncDisposable
{
  private readonly FakeClock _clock = new();
  private readonly FeatureFlags _flags = new();
  private readonly CountingRefresher _store = new();
  private readonly WarningLog _log = new();
  private readonly IConfigurationRoot _configuration =
    new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["FeatureManagement:Music"] = "false" }).Build();
  private readonly ServiceProvider _services;
  private FeatureFlagsRefresh? _refresh;

  public FeatureFlagsRefreshShould()
  {
    var services = new ServiceCollection();
    services.AddSingleton<IConfiguration>(_configuration);
    services.AddFeatureManagement();
    _services = services.BuildServiceProvider();
  }

  private async Task<FeatureFlagsRefresh> Started(IFeatureDefinitionProvider? definitions = null)
  {
    _refresh = new FeatureFlagsRefresh(_flags, _services.GetRequiredService<IFeatureManager>(),
      definitions ?? _services.GetRequiredService<IFeatureDefinitionProvider>(), [_store], _clock, _log);
    await _refresh.StartAsync(CancellationToken.None);
    return _refresh;
  }

  /// <summary>Moves the clock one poll on once the loop waits for it, and returns when the poll has asked the store.</summary>
  private async Task NextPoll()
  {
    var asked = _store.Asked;
    while (!_clock.Waiting)
      await Task.Yield();
    _clock.Advance(FeatureFlagsRefresh.Poll);
    await _store.AskedMoreThan(asked);
  }

  [Fact]
  public async Task Read_the_flags_before_the_host_serves_anything()
  {
    await Started();

    _flags.IsOn(HossFeatures.Music).Should().BeFalse();
    _store.Asked.Should().Be(0);
  }

  [Fact]
  public async Task Pick_up_a_change_on_the_next_poll()
  {
    await Started();
    var changed = new TaskCompletionSource();
    _flags.Changed += () => changed.TrySetResult();

    _configuration["FeatureManagement:Music"] = "true";
    _configuration.Reload();
    await NextPoll();

    await changed.Task.WaitAsync(TimeSpan.FromSeconds(10));
    _flags.IsOn(HossFeatures.Music).Should().BeTrue();
  }

  [Fact]
  public async Task Keep_the_flags_it_has_when_a_read_fails()
  {
    var definitions = new BreakableDefinitions(_services.GetRequiredService<IFeatureDefinitionProvider>());
    var refresh = await Started(definitions);

    definitions.Broken = true;
    await NextPoll();
    await refresh.StopAsync(CancellationToken.None);

    _flags.IsOn(HossFeatures.Music).Should().BeFalse();
    _log.Warnings.Should().ContainSingle().Which.Should().Contain("keeping the previous values");
  }

  public async ValueTask DisposeAsync()
  {
    if (_refresh is not null)
      await _refresh.StopAsync(CancellationToken.None);
    _refresh?.Dispose();
    await _services.DisposeAsync();
  }

  private sealed class CountingRefresher : IConfigurationRefresher
  {
    private int _asked;
    private readonly SemaphoreSlim _signal = new(0);

    public int Asked => Volatile.Read(ref _asked);

    public async Task AskedMoreThan(int count)
    {
      while (Asked <= count)
        await _signal.WaitAsync(TimeSpan.FromSeconds(10));
    }

    public Uri AppConfigurationEndpoint => new("https://localhost:1");
    public ILoggerFactory LoggerFactory { get; set; } = null!;

    public Task RefreshAsync(CancellationToken cancellationToken = default) => TryRefreshAsync(cancellationToken);

    public Task<bool> TryRefreshAsync(CancellationToken cancellationToken = default)
    {
      Interlocked.Increment(ref _asked);
      _signal.Release();
      return Task.FromResult(true);
    }

    public void ProcessPushNotification(PushNotification pushNotification, TimeSpan? maxDelay = null)
    {
    }
  }

  /// <summary>The real definitions until <see cref="Broken"/>: then every read throws, as a malformed flag would.</summary>
  private sealed class BreakableDefinitions(IFeatureDefinitionProvider real) : IFeatureDefinitionProvider
  {
    public volatile bool Broken;

    public Task<FeatureDefinition> GetFeatureDefinitionAsync(string featureName) =>
      Broken ? throw new FormatException("malformed flag") : real.GetFeatureDefinitionAsync(featureName);

    public IAsyncEnumerable<FeatureDefinition> GetAllFeatureDefinitionsAsync() => real.GetAllFeatureDefinitionsAsync();
  }

  private sealed class WarningLog : ILogger<FeatureFlagsRefresh>
  {
    public List<string> Warnings { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
      Func<TState, Exception?, string> formatter)
    {
      if (logLevel == LogLevel.Warning)
        lock (Warnings)
          Warnings.Add(formatter(state, exception));
    }
  }
}
