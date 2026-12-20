using Hoss.Features.Usage;

namespace Hoss.Tests.Features.Usage;

/// <summary>Usage events are capped per visit and for everyone together, per minute, so a loop can't flood the logs.</summary>
public class UsageThrottleShould
{
  private readonly StoppedClock _clock = new();

  [Fact]
  public void Let_a_visit_send_its_share_a_minute_and_then_wait_for_the_next()
  {
    var throttle = new UsageThrottle(_clock);
    var visit = Guid.NewGuid();

    for (var i = 0; i < UsageThrottle.PerVisit; i++)
      throttle.TryTake(visit).Should().BeTrue();
    throttle.TryTake(visit).Should().BeFalse("the visit used its share of this minute");

    _clock.Advance(TimeSpan.FromMinutes(1));
    throttle.TryTake(visit).Should().BeTrue("a new minute started");
  }

  [Fact]
  public void Count_each_visit_on_its_own()
  {
    var throttle = new UsageThrottle(_clock);
    var busy = Guid.NewGuid();
    for (var i = 0; i < UsageThrottle.PerVisit; i++)
      throttle.TryTake(busy);

    throttle.TryTake(Guid.NewGuid()).Should().BeTrue();
  }

  [Fact]
  public void Cap_everyone_together_whatever_the_visit()
  {
    var throttle = new UsageThrottle(_clock);
    for (var i = 0; i < UsageThrottle.PerMinute; i++)
      throttle.TryTake(Guid.NewGuid()).Should().BeTrue();

    throttle.TryTake(Guid.NewGuid()).Should().BeFalse("everyone together used this minute's share");
  }

  private sealed class StoppedClock : TimeProvider
  {
    private DateTimeOffset _now = new(2026, 12, 15, 20, 0, 30, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
  }
}
