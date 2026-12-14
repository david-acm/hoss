using Hoss.Features.Bots;

namespace Hoss.Tests.Features.Bots;

public class BotPaceShould
{
  private static readonly TimeSpan Min = TimeSpan.FromMilliseconds(1100);
  private static readonly TimeSpan Max = TimeSpan.FromMilliseconds(1500);

  [Fact]
  public void Always_wait_between_the_min_and_the_max()
  {
    var pace = new BotPace(new Random(7));

    Enumerable.Range(0, 10_000).Select(_ => pace.Between(Min, Max))
      .Should().AllSatisfy(delay => delay.Should().BeGreaterThanOrEqualTo(Min).And.BeLessThanOrEqualTo(Max));
  }

  [Fact]
  public void Spread_its_waits_over_the_whole_range()
  {
    var pace = new BotPace(new Random(7));

    var delays = Enumerable.Range(0, 10_000).Select(_ => pace.Between(Min, Max)).ToList();

    delays.Min().Should().BeLessThan(TimeSpan.FromMilliseconds(1110));
    delays.Max().Should().BeGreaterThan(TimeSpan.FromMilliseconds(1490));
    delays.Count(d => d < TimeSpan.FromMilliseconds(1300)).Should().BeInRange(4_500, 5_500, "uniform: half below the middle");
  }

  [Fact]
  public void Wait_the_same_for_the_same_seed() =>
    new BotPace(new Random(3)).Between(Min, Max).Should().Be(new BotPace(new Random(3)).Between(Min, Max));

  [Fact]
  public void Wait_exactly_the_min_when_it_equals_the_max() =>
    new BotPace(new Random(7)).Between(Min, Min).Should().Be(Min);

  [Fact]
  public void Not_wait_when_both_are_zero() =>
    new BotPace(new Random(7)).Between(TimeSpan.Zero, TimeSpan.Zero).Should().Be(TimeSpan.Zero);
}
