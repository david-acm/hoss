using Hoss.Ui;
using Microsoft.Extensions.Logging;

namespace Hoss.UiTests;

/// <summary>
/// The real hub client on SignalR's own transport (what the app runs; the chaos harness swaps only the transport). With
/// nothing listening the page still works, without live updates: the failed connect is logged, never thrown.
/// </summary>
public class GameHubClientShould
{
  [Fact]
  public async Task Log_no_live_updates_when_the_hub_cannot_be_reached()
  {
    var log = new ListLog();
    await using var hub = new GameHubClient(new ApiAddress(new Uri("http://127.0.0.1:9/")), log);   // the discard port: refused at once
    var raised = 0;
    hub.GameChanged += _ => { raised++; return Task.CompletedTask; };

    await hub.ConnectAsync(42);

    log.Entries.Should().ContainSingle().Which.Should().Match<(LogLevel Level, string Message)>(
      e => e.Level == LogLevel.Information && e.Message.StartsWith("No live updates for game 42"));
    raised.Should().Be(0);
  }

  [Fact]
  public async Task Send_no_reaction_without_a_live_connection()
  {
    await using var hub = new GameHubClient(new ApiAddress(new Uri("http://127.0.0.1:9/")), new ListLog());

    (await hub.ReactAsync(42, 1, "token", "nice")).Should().BeNull("a reaction belongs to its moment: never queued");
  }

  [Fact]
  public async Task Hold_no_lesson_without_a_live_connection()
  {
    await using var hub = new GameHubClient(new ApiAddress(new Uri("http://127.0.0.1:9/")), new ListLog());

    (await hub.HoldForLessonAsync(42, 1, "token", hold: true)).Should().BeNull("the bots simply do not wait");
  }

  [Fact]
  public async Task Keep_the_pages_word_quietly_without_a_live_connection()
  {
    var log = new ListLog();
    await using var hub = new GameHubClient(new ApiAddress(new Uri("http://127.0.0.1:9/")), log);

    await hub.ShowPageAsync(42, 1, "token", shown: false);

    log.Entries.Should().BeEmpty("it is said once there is a connection");
  }

  [Fact]
  public async Task Renew_nothing_without_a_live_connection()
  {
    var log = new ListLog();
    await using var hub = new GameHubClient(new ApiAddress(new Uri("http://127.0.0.1:9/")), log);

    await hub.RenewAsync();

    log.Entries.Should().BeEmpty("a page that is not connected has nothing to end");
  }

  [Fact]
  public async Task Dismiss_no_hand_summary_without_a_live_connection()
  {
    await using var hub = new GameHubClient(new ApiAddress(new Uri("http://127.0.0.1:9/")), new ListLog());

    (await hub.DismissHandSummaryAsync(42, 1, "token", 1)).Should().BeNull("a summary dismiss is ephemeral: never queued");
  }

  [Fact]
  public void Retry_every_2_seconds_for_a_minute_and_then_every_30_without_giving_up()
  {
    var hub = new Schedule();

    var second = TimeSpan.FromSeconds(1);   // up to one more at random, so that phones don't all come back in step
    Enumerable.Range(0, 30).Select(hub.Delay).Should().OnlyContain(wait => wait >= 2 * second && wait < 3 * second,
      "a network that is back must not cost the seat (docs/away.md)");
    hub.Delay(30).Should().BeGreaterThanOrEqualTo(30 * second).And.BeLessThan(31 * second);
    hub.Delay(int.MaxValue).Should().BeGreaterThanOrEqualTo(30 * second).And.BeLessThan(31 * second);
  }

  private sealed class Schedule() : GameHubClient(new ApiAddress(new Uri("http://127.0.0.1:9/")), new ListLog())
  {
    public TimeSpan Delay(int retry) => RetryDelay(retry);
  }

  private sealed class ListLog : ILogger<GameHubClient>
  {
    public List<(LogLevel Level, string Message)> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
      Entries.Add((logLevel, formatter(state, exception)));
  }
}
