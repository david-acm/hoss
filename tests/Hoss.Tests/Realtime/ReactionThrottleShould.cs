using Hoss.Features.QuickReactions;
using Hoss.Realtime;

namespace Hoss.Tests.Realtime;

/// <summary>One quick reaction per seat per three seconds (the hub asks before it relays one).</summary>
public class ReactionThrottleShould
{
  private readonly StoppedClock _clock = new();

  [Fact]
  public void Let_a_seat_react_once_and_then_wait_three_seconds()
  {
    var throttle = new ReactionThrottle(_clock);

    throttle.TryTake(4242, 0).Should().BeTrue();
    _clock.Advance(QuickReactions.Gap - TimeSpan.FromMilliseconds(1));
    throttle.TryTake(4242, 0).Should().BeFalse("less than three seconds went by");
    _clock.Advance(TimeSpan.FromMilliseconds(1));
    throttle.TryTake(4242, 0).Should().BeTrue();
  }

  [Fact]
  public void Not_start_the_wait_over_on_a_refused_reaction()
  {
    var throttle = new ReactionThrottle(_clock);
    throttle.TryTake(4242, 0);

    _clock.Advance(TimeSpan.FromSeconds(2));
    throttle.TryTake(4242, 0).Should().BeFalse();
    _clock.Advance(TimeSpan.FromSeconds(1));

    throttle.TryTake(4242, 0).Should().BeTrue("the refused one at 2 s did not count");
  }

  [Fact]
  public void Count_each_seat_and_each_game_on_its_own()
  {
    var throttle = new ReactionThrottle(_clock);
    throttle.TryTake(4242, 0);

    throttle.TryTake(4242, 1).Should().BeTrue("another seat");
    throttle.TryTake(1717, 0).Should().BeTrue("the same seat at another table");
  }

  private sealed class StoppedClock : TimeProvider
  {
    private DateTimeOffset _now = new(2026, 12, 15, 20, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
  }
}
