using Alba;
using Hoss.Domain;
using Hoss.Features.Bots;
using Microsoft.Extensions.DependencyInjection;
using Polecat;
using Wolverine.Tracking;

namespace Hoss.WebTests.Harness;

/// <summary>
/// Base for the per-slice Alba tests: a clean database per test, and <see cref="TrackAsync"/> to wait —
/// deterministically, never with a delay — for every message a request cascades through the outbox.
/// </summary>
[Collection(nameof(IntegrationCollection))]
public abstract class IntegrationTest(AppFixture fixture) : IAsyncLifetime
{
  protected IAlbaHost Host => fixture.Host;

  protected RecordingHubContext Hub => fixture.Hub;

  protected CapturedLogs Logs => fixture.Logs;

  protected FakeClock LessonClock => fixture.LessonClock;

  protected FakeClock TablesClock => fixture.TablesClock;

  protected FakeClock AwayClock => fixture.AwayClock;

  protected void LimitTables(int? bots, int? friends) => fixture.LimitTables(bots, friends);

  /// <summary>The time limit on answering a Hoss in seconds (docs/hoss-answer-time.md); each test starts with 0, no limit.</summary>
  protected void LimitHossAnswers(int seconds) => fixture.LimitHossAnswers(seconds);

  public Task InitializeAsync() => fixture.ResetAsync();

  public Task DisposeAsync() => Task.CompletedTask;

  protected Task<ITrackedSession> TrackAsync(Func<Task> request) => Host.ExecuteAndWaitAsync(request);

  /// <summary>Runs a scenario inside a tracked session and returns both.</summary>
  protected async Task<(IScenarioResult Result, ITrackedSession Tracked)> TrackScenarioAsync(Action<Scenario> configure)
  {
    IScenarioResult? result = null;
    var tracked = await TrackAsync(async () => result = await Host.Scenario(configure));
    return (result!, tracked);
  }

  protected async Task<IReadOnlyList<object>> EventsOf(int gameId)
  {
    await using var session = Host.Services.GetRequiredService<IDocumentStore>().QuerySession();
    var events = await session.Events.FetchStreamAsync(GameId.StreamKeyFor(gameId));
    return [.. events.Select(e => e.Data)];
  }

  /// <summary>When each event of the game was stored.</summary>
  protected async Task<IReadOnlyList<DateTimeOffset>> TimesOf(int gameId)
  {
    await using var session = Host.Services.GetRequiredService<IDocumentStore>().QuerySession();
    var events = await session.Events.FetchStreamAsync(GameId.StreamKeyFor(gameId));
    return [.. events.Select(e => e.Timestamp)];
  }

  protected async Task<HossGame?> SnapshotOf(int gameId)
  {
    await using var session = Host.Services.GetRequiredService<IDocumentStore>().QuerySession();
    return await session.LoadAsync<HossGame>(GameId.StreamKeyFor(gameId));
  }
}
