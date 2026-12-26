using System.Text.Json.Serialization;
using Hoss.Domain;
using Hoss.Domain.Bots;

namespace Hoss.Features.Bots;

/// <summary>
/// A scheduled bot move: the bot at <paramref name="Seat"/> plays in game <paramref name="GameId"/> if the
/// stream is still at <paramref name="Version"/> (nothing happened since it was scheduled). At a person's seat it is
/// their time to answer a Hoss running out (<see cref="TimeUp"/>).
/// </summary>
public record BotTurn(int GameId, Seat Seat, long Version)
{
  /// <summary>The stream the turn plays in ("hoss-{id}"); [WriteAggregate] loads it from here.</summary>
  [JsonIgnore]
  public string StreamKey => Domain.GameId.StreamKeyFor(GameId);

  /// <summary>
  /// When the turn was meant to start: the <see cref="GameChanged"/>'s send time plus the drawn thinking time (and any
  /// LEARN TO PLAY hold), set by <see cref="BotDriverHandler"/> for the <c>hoss.bot.lateness</c> metric
  /// (<see cref="Telemetry.BotMetrics"/>). Null on a turn sent without one (<see cref="BotRecovery"/>'s, or one stored
  /// before it existed); it plays no part in the move.
  /// </summary>
  public DateTimeOffset? DueAt { get; init; }

  /// <summary>
  /// The bot's randomness for this turn: seeded from the game, the version and the seat, so a turn always
  /// decides the same way (a game with bots replays, and the tests are deterministic).
  /// </summary>
  public Random Dice() => new(unchecked((GameId * 1_000_003) ^ (int)(Version * 7_919) ^ (Seat.Number * 104_729)));

  /// <summary>
  /// The bot turn due now, or null when only humans (or nobody) are to move. After a Hoss the other three are asked at once:
  /// a bot among them answers in its own time, whether or not the person beside it has; of several bots, one answers and the
  /// change that makes brings the next one's turn.
  /// </summary>
  public static BotTurn? Due(HossGame game)
  {
    foreach (var seat in game.ToMove)
      if (game.Players.FirstOrDefault(p => p.Seat == seat) is { Bot: not null } && BotView.DecisionFor(game, seat) is not null)
        return new BotTurn(game.GameId.Value, seat, game.Version);
    return null;
  }

  /// <summary>
  /// The turn that ends the wait for people who have not answered a Hoss in time (rule 5), at the first of their seats; null
  /// when no Hoss waits for an answer, or a bot still has to give one (it does by itself, and the change that makes brings
  /// this turn). It passes for every seat still asked (<see cref="PlaceBid.PlaceBidDecider.TimeUp"/>).
  /// </summary>
  public static BotTurn? TimeUp(HossGame game) =>
    game.AnsweringAHoss && Due(game) is null ? new BotTurn(game.GameId.Value, game.ToMove[0], game.Version) : null;

  /// <summary>
  /// How long to wait before this game's due bot moves: the deal after a scored hand waits
  /// <see cref="BotSettings.DealDelay"/> so the hand summary can be read; every other move waits a time
  /// <paramref name="pace"/> draws between <see cref="BotSettings.MoveDelayMin"/> and <see cref="BotSettings.MoveDelayMax"/>,
  /// less after the first answer to a Hoss (<see cref="NextAnswer"/>) or with little time for it (<see cref="Hurry"/>), the first bid of a hand after the deal has landed on screen too (<see cref="BotSettings.FirstBidDelay"/>), and the
  /// first bid of a game a bot dealt after the pairing reveal as well (<see cref="BotSettings.RevealDelay"/>).
  /// </summary>
  public static TimeSpan DelayFor(HossGame game, BotSettings settings, BotPace pace)
  {
    if (game.Stage == GameStage.ReadyToDeal && game.HandNumber > 0)
      return settings.DealDelay;
    var move = pace.Between(settings.MoveDelayMin, settings.MoveDelayMax);
    if (game.AnsweringAHoss)
      return move * (game.Bids[^1].Bid == Bid.Hoss ? 1 : NextAnswer) * Hurry(game);
    if (game.Stage != GameStage.Bidding || game.Bids.Count > 0)
      return move;
    return move + settings.FirstBidDelay + (FirstDealByABot(game) ? settings.RevealDelay : TimeSpan.Zero);
  }

  /// <summary>
  /// Up to three bots answer a Hoss one after the other, though all were asked at the same time: after the first answer the
  /// next one has had its time to think, so it waits only this share of a move. All three are in well before the time is up
  /// (<see cref="BidRules.HossAnswerSeconds"/>, or less: <see cref="Hurry"/>).
  /// </summary>
  private const double NextAnswer = 0.4;

  /// <summary>With less time to answer than the default the bots answer that much sooner; with more, or no limit, no later.</summary>
  private static double Hurry(HossGame game) =>
    game.AnswerSeconds is { } seconds ? Math.Min(1.0, (double)seconds / BidRules.HossAnswerSeconds) : 1;

  /// <summary>The game's first hand, dealt by a bot: the people at the table watched the pairing reveal meanwhile.</summary>
  private static bool FirstDealByABot(HossGame game) =>
    game.HandNumber == 1 && game.Dealer is { } dealer && game.Players.Any(p => p.Seat == dealer && p.Bot is not null);
}
