using System.Text.Json.Serialization;
using Hoss.Domain;

namespace Hoss.Features.Bots;

/// <summary>
/// A scheduled bot move: the bot at <paramref name="Seat"/> plays in game <paramref name="GameId"/> if the
/// stream is still at <paramref name="Version"/> (nothing happened since it was scheduled).
/// </summary>
public record BotTurn(int GameId, Seat Seat, long Version)
{
  /// <summary>The stream the turn plays in ("hoss-{id}"); [WriteAggregate] loads it from here.</summary>
  [JsonIgnore]
  public string StreamKey => Domain.GameId.StreamKeyFor(GameId);

  /// <summary>
  /// The bot's randomness for this turn: seeded from the game, the version and the seat, so a turn always
  /// decides the same way (a game with bots replays, and the tests are deterministic).
  /// </summary>
  public Random Dice() => throw new NotImplementedException();

  /// <summary>The bot turn due now, or null when a human (or nobody) is to move.</summary>
  public static BotTurn? Due(HossGame game) => throw new NotImplementedException();

  /// <summary>How long to wait before this game's due bot moves.</summary>
  public static TimeSpan DelayFor(HossGame game, BotSettings settings) => throw new NotImplementedException();
}
