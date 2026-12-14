using System.Text.Json.Serialization;
using Hoss.Domain;
using Hoss.Domain.Bots;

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
  public Random Dice() => new(unchecked((GameId * 1_000_003) ^ (int)(Version * 7_919) ^ (Seat.Number * 104_729)));

  /// <summary>The bot turn due now, or null when a human (or nobody) is to move.</summary>
  public static BotTurn? Due(HossGame game) =>
    game.CurrentSeat is { } seat
    && game.Players.FirstOrDefault(p => p.Seat == seat) is { Bot: not null }
    && BotView.DecisionFor(game, seat) is not null
      ? new BotTurn(game.GameId.Value, seat, game.Version)
      : null;

  /// <summary>
  /// How long to wait before this game's due bot moves: the deal after a scored hand waits
  /// <see cref="BotSettings.DealDelay"/> so the hand summary can be read; every other move waits a time
  /// <paramref name="pace"/> draws between <see cref="BotSettings.MoveDelayMin"/> and <see cref="BotSettings.MoveDelayMax"/>.
  /// </summary>
  public static TimeSpan DelayFor(HossGame game, BotSettings settings, BotPace pace) =>
    game.Stage == GameStage.ReadyToDeal && game.HandNumber > 0
      ? settings.DealDelay
      : pace.Between(settings.MoveDelayMin, settings.MoveDelayMax);
}
