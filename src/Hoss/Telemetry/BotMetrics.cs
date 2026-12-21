using System.Diagnostics;
using System.Diagnostics.Metrics;
using Hoss.Domain;

namespace Hoss.Telemetry;

/// <summary>
/// How late the bots run under load (docs/telemetry.md#bot-lateness-and-queue-wait), on <see cref="TurnMetrics.MeterName"/>:
/// <list type="bullet">
/// <item><c>hoss.bot.queue_wait</c> (ms): how long a message waited in its local queue before its handler started, from
/// Wolverine's envelope <c>SentAt</c>; <c>message</c> is <c>game_changed</c> (the bot driver's copy, on the <c>bots</c>
/// queue) or <c>bot_turn</c>.</item>
/// <item><c>hoss.bot.lateness</c> (ms): how much later a bot's turn started than it was meant to: the
/// <c>GameChanged</c>'s send time plus the drawn thinking time (and any LEARN TO PLAY hold), carried on the turn as
/// <c>BotTurn.DueAt</c>.</item>
/// </list>
/// Tags are fixed and low-cardinality (<c>message</c>; <c>bot_level</c>, <c>stage</c>, <c>stale</c>): never a game code,
/// seat, player id or name. "Now" is the injected <see cref="TimeProvider"/>; the envelope's <c>SentAt</c> is Wolverine's
/// stamp from the system clock, which is the same clock as <see cref="TimeProvider.System"/> in production.
/// </summary>
public sealed class BotMetrics : IDisposable
{
  public const string LatenessName = "hoss.bot.lateness";
  public const string QueueWaitName = "hoss.bot.queue_wait";
  public const string Unit = "ms";

  /// <summary>The <c>message</c> tag of the bot driver's copy of a <c>GameChanged</c>.</summary>
  public const string GameChangedMessage = "game_changed";

  /// <summary>The <c>message</c> tag of a <c>BotTurn</c>.</summary>
  public const string BotTurnMessage = "bot_turn";

  private readonly TimeProvider _clock;
  private readonly Histogram<double> _lateness;
  private readonly Histogram<double> _queueWait;

  public BotMetrics(TimeProvider clock)
  {
    _clock = clock;
    _lateness = Meter.CreateHistogram<double>(LatenessName, Unit,
      "How much later a bot's turn started than the GameChanged's send time plus the bot's drawn thinking time.");
    _queueWait = Meter.CreateHistogram<double>(QueueWaitName, Unit,
      "How long a bot driver's GameChanged or a BotTurn waited in its local queue before its handler started.");
  }

  /// <summary>The meter the instruments are on (named <see cref="TurnMetrics.MeterName"/>); the tests listen to this one.</summary>
  public Meter Meter { get; } = new(TurnMetrics.MeterName);

  /// <summary>Now, by the injected clock.</summary>
  public DateTimeOffset Now => _clock.GetUtcNow();

  /// <summary>Records <see cref="QueueWaitName"/>: now minus <paramref name="sentAt"/>, at least 0 (nothing without a send time).</summary>
  public void QueueWaited(string message, DateTimeOffset sentAt)
  {
    if (sentAt != default)
      _queueWait.Record(Milliseconds(Now - sentAt), new TagList { { "message", message } });
  }

  /// <summary>
  /// Records <see cref="LatenessName"/> for a bot turn starting now, meant to start at <paramref name="dueAt"/> (nothing
  /// for a turn sent without one: <c>BotRecovery</c>'s). <paramref name="stale"/>: the stream moved past the turn, which
  /// is dropped.
  /// </summary>
  public void TurnStarted(DateTimeOffset? dueAt, HossGame game, Seat seat, bool stale)
  {
    if (dueAt is not { } due)
      return;

    _lateness.Record(Milliseconds(Now - due), new TagList
    {
      { "bot_level", BotLevelTag(game.Players.FirstOrDefault(p => p.Seat == seat)?.Bot) },
      { "stage", StageTag(game.Stage) },
      { "stale", stale ? "true" : "false" },
    });
  }

  private static double Milliseconds(TimeSpan elapsed) => Math.Max(0.0, elapsed.TotalMilliseconds);

  private static string StageTag(GameStage stage) => stage switch
  {
    GameStage.ReadyToDeal => "deal",
    GameStage.Bidding => "bidding",
    GameStage.SelectingTrump => "trump",
    GameStage.Exchanging => "hoss_swap",
    GameStage.Playing => "play",
    _ => "other",
  };

  private static string BotLevelTag(BotLevel? level) => level switch
  {
    BotLevel.Easy => "easy",
    BotLevel.Medium => "medium",
    BotLevel.Hard => "hard",
    _ => "none",
  };

  public void Dispose() => Meter.Dispose();
}
