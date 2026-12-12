namespace Hoss.Domain.Bots;

/// <summary>
/// Picks a bot's move: one pure strategy per <see cref="BotLevel"/>, deciding from the seat's
/// <see cref="BotView"/> only. <paramref name="rng"/> is the only randomness, so a seeded one replays a game.
/// </summary>
public static class BotBrain
{
  public static BotMove Decide(BotView view, BotLevel level, Random rng) => throw new NotImplementedException();
}
