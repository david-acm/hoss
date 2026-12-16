using Hoss.Domain;
using Hoss.Domain.Bots;

namespace Hoss.Features.GetGame;

/// <summary>Hard's advice per game, version and seat (stub).</summary>
public sealed class AdviceCache(TimeProvider clock)
{
  public static readonly TimeSpan DefaultBudget = TimeSpan.FromMilliseconds(250);

  internal TimeSpan Budget { get; init; } = DefaultBudget;

  internal Func<BotView, Random, Advice?> Hard { get; init; } = (_, _) => null;

  internal int Computed => 0;

  public TimeProvider Clock => clock;

  public Task<Advice?> ForAsync(HossGame game, Seat seat, CancellationToken ct) => throw new NotImplementedException();

  internal static int Seed(HossGame game, Seat seat) => throw new NotImplementedException();
}
