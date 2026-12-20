namespace Hoss.Domain.Bots;

/// <summary>
/// Picks a bot's move: one pure strategy per <see cref="BotLevel"/>, deciding from the seat's
/// <see cref="BotView"/> only. <paramref name="rng"/> is the only randomness, so a seeded one replays a game.
/// A new level is a new strategy class and one more arm here.
/// </summary>
public static class BotBrain
{
  public static BotMove Decide(BotView view, BotLevel level, Random rng) => level switch
  {
    BotLevel.Easy => EasyBot.Decide(view, rng),
    BotLevel.Medium => MediumBot.Decide(view, rng),
    BotLevel.Hard => HardBot.Decide(view, rng),
    _ => throw new ArgumentOutOfRangeException(nameof(level), level, "No strategy for this level."),
  };
}
