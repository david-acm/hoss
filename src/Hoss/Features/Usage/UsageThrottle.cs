namespace Hoss.Features.Usage;

public sealed class UsageThrottle(TimeProvider clock)
{
  public const int PerVisit = 60;

  public const int PerMinute = 1200;

  public bool TryTake(Guid visit) => throw new NotImplementedException(clock.ToString());
}
