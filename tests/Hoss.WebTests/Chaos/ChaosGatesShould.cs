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
