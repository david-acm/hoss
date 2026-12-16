using Hoss.Domain;
using Hoss.Domain.Bots;

namespace Hoss.Features.GetGame;

/// <summary>Advice for one seat's own move (stub).</summary>
public static class Advisor
{
  public static Advice? For(BotView view, BotLevel level, Random rng) => throw new NotImplementedException();

  internal static AdviceReason Why(BotView view, BotMove move) => throw new NotImplementedException();
}
