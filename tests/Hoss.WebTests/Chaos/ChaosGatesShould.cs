using Hoss.WebTests.Harness.Chaos;

namespace Hoss.WebTests.Chaos;

/// <summary>
/// The hold seams on their own (no host): a reset must let every held step go, including one that already arrived and
/// is waiting. Otherwise a step stranded by one test keeps its handler's slot for the rest of the host's life: in the
/// first nightly run each shard's last seeds found their bots' turns never came, after earlier seeds had left bot turns
/// waiting at a gate nobody released.
/// </summary>
public class ChaosGatesShould
{
  [Fact]
  public async Task Let_a_held_bot_turn_that_already_arrived_go_on_clear()
  {
    var gates = new ChaosBotGates();
    var hold = gates.Hold(110151);
    var waiting = gates.BeforeAsync(110151, CancellationToken.None);
    hold.HasArrived.Should().BeTrue("the bot turn is waiting at the gate");

    gates.Clear();

    await waiting.WaitAsync(ChaosHold.Patience);
    waiting.IsCompletedSuccessfully.Should().BeTrue("a reset lets every held bot turn go, even one already waiting");
  }

  [Fact]
  public async Task Let_a_held_notification_that_already_arrived_go_on_clear()
  {
    var gates = new ChaosNotificationGates();
    gates.Hold(110151, ChaosChain.BotDriver);
    var waiting = gates.BeforeAsync(ChaosChain.BotDriver, 110151, CancellationToken.None);

    gates.Clear();

    await waiting.WaitAsync(ChaosHold.Patience);
    waiting.IsCompletedSuccessfully.Should().BeTrue("a reset lets every held notification go, even one already waiting");
  }

  /// <summary>
  /// #314, #165: ExploreShould keeps the table quiet with one hold on the game's next bot turn. A graceful restart
  /// cancels the turn waiting at that hold, but the hold still says it arrived, and it has already left the queue. The
  /// new host's bot recovery sends the due turn again; if that turn arrives before the run arms the next hold, nothing
  /// holds it and it commits while the fold is compared. A standing hold keeps every bot turn of the game waiting, and a
  /// cancelled turn no longer counts as arrived.
  /// </summary>
  [Fact]
  public async Task Keep_every_bot_turn_waiting_after_the_held_turn_is_cancelled()
  {
    var gates = new ChaosBotGates();
    var stand = gates.HoldAll(150024);
    using var stop = new CancellationTokenSource();
    var held = gates.BeforeAsync(150024, stop.Token);
    stand.HasArrived.Should().BeTrue("the bot turn is waiting at the standing hold");

    await stop.CancelAsync();
    var cancelled = async () => await held;
    await cancelled.Should().ThrowAsync<OperationCanceledException>();

    stand.HasArrived.Should().BeFalse("a cancelled turn is no longer waiting at the gate");

    var recovered = gates.BeforeAsync(150024, CancellationToken.None);
    recovered.IsCompleted.Should().BeFalse("the recovered bot turn waits at the standing hold, so the quiet check sees a quiet table");
    stand.HasArrived.Should().BeTrue("the recovered bot turn is waiting");

    var duplicate = gates.BeforeAsync(150024, CancellationToken.None);
    duplicate.IsCompleted.Should().BeFalse("a duplicate bot turn waits too while the standing hold is on");

    stand.Release();
    await recovered.WaitAsync(ChaosHold.Patience);
    duplicate.IsCompleted.Should().BeFalse("letting one turn go leaves the other waiting");

    gates.Clear();
    await duplicate.WaitAsync(ChaosHold.Patience);
  }

  [Fact]
  public void Let_a_hold_nobody_reached_go_on_clear()
  {
    var gates = new ChaosBotGates();
    var hold = gates.Hold(110151);

    gates.Clear();

    hold.IsReleased.Should().BeTrue();
  }

  [Fact]
  public void Not_carry_a_cleared_hold_into_the_next_test()
  {
    var gates = new ChaosBotGates();
    gates.Hold(110151);
    gates.Clear();

    gates.BeforeAsync(110151, CancellationToken.None).IsCompletedSuccessfully.Should().BeTrue("after a reset no old hold catches a new turn");
  }
}
