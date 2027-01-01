using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.Bots;
using Hoss.WebTests.Harness.Chaos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Configuration;
using Wolverine.Runtime;
using Xunit.Abstractions;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Chaos;

/// <summary>
/// #91: a <see cref="GameChanged"/> push, the bot-driver run that follows the same commit, or a <see cref="BotTurn"/> that
/// fails once or meets a host stop: retried and delivered, or lost? Each experiment injects its fault, releases it, and
/// ends with the whole steady state of #90 (convergence <b>without anyone acting</b>, no stuck table, no dead letters).
/// </summary>
[Trait("Category", "Chaos")]
public class GameChangedDeliveryShould(ChaosAppFixture fixture, ITestOutputHelper output) : ChaosExperiment(fixture)
{
  /// <summary>
  /// How long a stopped host's unfinished messages may take to reach the next host: Wolverine's own recovery, at the
  /// timings in <c>CritterStack</c>: up to about 45 s after a graceful restart (the released envelopes wait for the new
  /// node's looks) and 60 to 90 s after a kill (the dead node is ejected after missed health checks, then its envelopes
  /// are released). The start's bot recovery (#92) is usually first.
  /// </summary>
  private static readonly TimeSpan Recovery = TimeSpan.FromSeconds(120);

  // 1. The push throws once.
  [Fact]
  public async Task Show_every_player_a_change_whose_push_failed_once()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    Pushes.Fail(gameId);

    await TrackAsync(() => bob.ReadyAsync());

    Pushes.FailuresFor(gameId).Should().Be(1);
    await ConvergeAsync(gameId, ann, bob);   // Ann hears of Bob's ready with nobody acting
    await TrackAsync(() => ann.ReadyAsync());   // then a human plays on
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  // 2. The push handler's snapshot load throws once (a transient SQL error).
  [Fact]
  public async Task Show_every_player_a_change_whose_push_could_not_load_the_game_once()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    Loads.Fail(gameId, ChaosChain.Push);

    await TrackAsync(() => bob.ReadyAsync());

    Loads.FailuresFor(gameId, ChaosChain.Push).Should().Be(1);
    await ConvergeAsync(gameId, ann, bob);
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  // 3. The bot driver's snapshot load throws once while a bot is due.
  [Fact]
  public async Task Move_a_due_bot_whose_driver_could_not_load_the_game_once()
  {
    var (gameId, ann) = await BotTableAsync();
    Loads.Fail(gameId, ChaosChain.BotDriver);

    await TrackAsync(() => ann.ReadyAsync());

    Loads.FailuresFor(gameId, ChaosChain.BotDriver).Should().Be(1);
    await AssertSteadyStateAsync(gameId, [ann]);   // the bot on seat 1 deals with nobody acting
    (await LedgerAsync(gameId)).Deals(hand: 1).Should().Be(1);
  }

  // 4. BotTurnHandler throws a non-concurrency exception once (a transient SQL error on its load or commit).
  [Fact]
  public async Task Move_a_due_bot_whose_turn_failed_once()
  {
    var (gameId, ann) = await BotTableAsync();
    Bots.Fail(gameId);

    await TrackAsync(() => ann.ReadyAsync());

    Bots.FailuresFor(gameId).Should().Be(1);
    await AssertSteadyStateAsync(gameId, [ann]);
    (await LedgerAsync(gameId)).Deals(hand: 1).Should().Be(1, "the retried turn deals once");
  }

  [Fact]
  public async Task Move_a_due_bot_whose_turn_load_failed_once()
  {
    var (gameId, ann) = await BotTableAsync();
    Loads.Fail(gameId, ChaosChain.BotTurn);

    await TrackAsync(() => ann.ReadyAsync());

    Loads.FailuresFor(gameId, ChaosChain.BotTurn).Should().Be(1);
    await AssertSteadyStateAsync(gameId, [ann]);
    (await LedgerAsync(gameId)).Deals(hand: 1).Should().Be(1, "the retried turn deals once");
  }

  // After the retries: one Error line with the game and the message type, and the dead letter.
  [Fact]
  public async Task Log_one_error_with_the_game_when_a_push_keeps_failing()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    Pushes.Fail(gameId, times: 1_000);

    await TrackAsync(() => bob.ReadyAsync());

    var errors = await Fixture.Logs.WaitForAsync(e => e.Level == LogLevel.Error && e.Properties.ContainsKey("MessageType"), ChaosHold.Patience);
    errors.Should().ContainSingle().Which.Properties.Should()
      .Contain("GameId", gameId).And.Contain("MessageType", nameof(GameChanged));
    Pushes.FailuresFor(gameId).Should().BeGreaterThan(1, "the push was retried before it was given up");
    (await SteadyState.DeadLettersAsync(Host)).Should().ContainSingle();
  }

  // 5. Routing: what endpoint serves each GameChanged chain and BotTurn, and is it stored before it is handled?
  [Fact]
  public void Route_game_changes_through_durable_local_queues()
  {
    var runtime = Host.Services.GetRequiredService<IWolverineRuntime>();
    using var scope = Host.Services.CreateScope();
    var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

    var changed = bus.PreviewSubscriptions(new GameChanged(1));
    var turn = bus.PreviewSubscriptions(new BotTurn(1, new Seat(1), 1));
    foreach (var route in changed.Concat(turn))
    {
      var endpoint = runtime.Options.Transports.AllEndpoints().Single(e => e.Uri == route.Destination);
      output.WriteLine($"{route.MessageType}: {route.Destination} {endpoint.Mode}");
    }

    changed.Should().HaveCount(2, "one envelope per GameChanged handler (the push and the bot driver)");
    foreach (var route in changed)
      runtime.Options.Transports.AllEndpoints().Single(e => e.Uri == route.Destination).Mode
        .Should().Be(EndpointMode.Durable, $"GameChanged to {route.Destination} is stored with the commit, so a stop before it is handled loses nothing");
  }

  // 6. A graceful stop between the commit and the push (and the bot driver): delivered by the new host?
  [Fact]
  public Task Deliver_a_committed_change_after_a_restart_between_commit_and_push() =>
    StopBetweenCommitAndPushAsync(() => Fixture.RestartAsync());

  // 7. The same with a kill.
  [Fact]
  public Task Deliver_a_committed_change_after_a_kill_between_commit_and_push() =>
    StopBetweenCommitAndPushAsync(() => Fixture.KillAsync());

  /// <summary>
  /// Ann's ready commits on a bot table, both GameChanged chains are held before they read the game, and the host stops.
  /// The new host must push the committed table and move the due bot, with nobody acting. Ann's own page would re-read on
  /// its reconnect anyway, so the push itself is what is checked (<see cref="ChaosHubFaults.SentFor"/>), and the bot's
  /// deal shows the driver ran.
  /// </summary>
  private async Task StopBetweenCommitAndPushAsync(Func<Task> stop)
  {
    var (gameId, ann) = await BotTableAsync();
    long committed;
    using (var push = Notifications.Hold(gameId, ChaosChain.Push))
    using (var driver = Notifications.Hold(gameId, ChaosChain.BotDriver))
    {
      await ann.ReadyAsync();
      await Task.WhenAll(push.Reached, driver.Reached);
      committed = (await ReadServerAsync(gameId)).Version;
      Pushes.SentFor(gameId).Should().NotContain(committed);

      await stop();   // the held handlers see their host's token cancelled
    }

    var started = System.Diagnostics.Stopwatch.StartNew();
    await WaitForAsync(async () => (await LedgerAsync(gameId)).Deals(hand: 1) == 1, "the due bot deals after the stop");
    await WaitForAsync(() => Task.FromResult(Pushes.SentFor(gameId).Any(v => v >= committed)), "the committed table is pushed after the stop");
    output.WriteLine($"Delivered {started.Elapsed.TotalSeconds:0.0}s after the new host started; sent {string.Join(",", Pushes.SentFor(gameId))}");
    await PagesReloadAsync(gameId, ann);   // the start's bot recovery (#92) can move the bots before Ann's hub reconnects
    await AssertSteadyStateAsync(gameId, [ann]);
  }

  /// <summary>Waits for <paramref name="condition"/>, re-checking on every push attempt, up to <see cref="Recovery"/>.</summary>
  private async Task WaitForAsync(Func<Task<bool>> condition, string because)
  {
    using var window = new CancellationTokenSource(Recovery);
    while (true)
    {
      var attempted = Pushes.NextAttemptAsync(window.Token);   // taken before checking, so no attempt is missed
      if (await condition())
        return;
      try
      {
        await attempted;
      }
      catch (OperationCanceledException) when (window.IsCancellationRequested)
      {
        (await condition()).Should().BeTrue($"{because} within {Recovery.TotalSeconds:0}s");
        return;
      }
    }
  }
}
