using System.Diagnostics;
using System.Diagnostics.Metrics;
using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Telemetry;

/// <summary>
/// Per-turn think-time telemetry (docs/telemetry.md): emits the aggregated zero-PII histogram
/// <c>hoss.turn.duration</c> (ms) on <see cref="MeterName"/> (<c>Hoss.Gameplay</c>) for human and bot turns
/// across bidding, trump selection, Hoss partner exchange, and card play.
/// </summary>
public sealed class TurnMetrics : IDisposable
{
  public const string MeterName = "Hoss.Gameplay";
  public const string MetricName = "hoss.turn.duration";
  public const string Unit = "ms";

  /// <summary>
  /// Default Wood <c>CardMotion.TakenTrick</c> duration at <c>MotionPace.Table = 1.3</c>
  /// (<c>round(420 × 1.3) + round(885 × 1.3) + round(440 × 1.3) = 546 + 1150 + 572 = 2268 ms</c>), subtracted from a
  /// human's trick-lead duration after a completed trick. Bots do not wait for client CSS animations, so their trick
  /// leads are not adjusted. <c>TurnDurationShould</c> (Hoss.WebTests) pins this to the paced Wood <c>TakenTrick</c>.
  /// </summary>
  public static readonly TimeSpan TakenTrickAnimation = TimeSpan.FromMilliseconds(2268);

  /// <summary>Abandoned game clocks older than this are pruned once <see cref="MaxEntries"/> is reached.</summary>
  public static readonly TimeSpan StaleAfter = TimeSpan.FromHours(1);

  public const int MaxEntries = 1024;

  private readonly TimeProvider _clock;
  private readonly Meter _meter;
  private readonly Histogram<double> _duration;
  private readonly Lock _gate = new();
  private readonly Dictionary<int, TurnClock> _clocks = [];

  public TurnMetrics(TimeProvider clock)
  {
    _clock = clock;
    _meter = new(new MeterOptions(MeterName) { Scope = this });   // a listener can tell one host's meter from another's
    _duration = _meter.CreateHistogram<double>(MetricName, Unit,
      "Per-turn think time from when the previous turn became actionable until the move was submitted.");
  }

  /// <summary>
  /// Updates the per-game turn clock and, when <paramref name="events"/> commits a player's turn against
  /// <paramref name="before"/>, records <see cref="MetricName"/> with fixed low-cardinality tags and zero PII.
  /// </summary>
  public void Record(HossGame before, IReadOnlyList<object> events)
  {
    var gameId = before.GameId.Value;
    var now = _clock.GetUtcNow();

    foreach (var e in events)
    {
      switch (e)
      {
        case V1.HandDealt:
          SetClock(gameId, new TurnClock(now, AfterTrickWon: false));
          return;
        case V1.PlayerLeft:
          ClearClock(gameId);
          return;
        case V1.BotTookSeat:
        case V1.PlayerReturned:
          if (IsTurnStage(before.Stage))
            SetClock(gameId, new TurnClock(now, AfterTrickWon: false));
          return;
        case V1.BidPlaced bid:
          RecordTurn(before, bid.PlayerId, "bidding", events, now);
          return;
        case V1.TrumpSelected trump:
          RecordTurn(before, trump.PlayerId, "trump", events, now);
          return;
        case V1.PartnerCardAsked asked:
          RecordTurn(before, asked.PlayerId, "hoss_swap", events, now);
          return;
        case V1.PartnerCardGiven given:
          RecordTurn(before, given.PlayerId, "hoss_swap", events, now);
          return;
        case V1.CardPlayed played:
          RecordTurn(before, played.PlayerId, "play", events, now);
          return;
      }
    }
  }

  private void RecordTurn(HossGame before, PlayerId playerId, string stage, IReadOnlyList<object> events, DateTimeOffset now)
  {
    var gameId = before.GameId.Value;
    var handEnded = events.Any(e => e is V1.HandScored or V1.GameWon);
    var trickWon = !handEnded && events.Any(e => e is V1.TrickWon);

    TurnClock? previous;
    lock (_gate)
    {
      previous = _clocks.TryGetValue(gameId, out var prev) ? prev : null;
      if (handEnded)
        _clocks.Remove(gameId);
      else if (before.ToMove.Count == 1 || previous is null || events.Any(e => e is V1.BiddingWon))   // the seats answering a Hoss were asked together: each one's time runs from the Hoss
        SetClockLocked(gameId, new TurnClock(now, AfterTrickWon: trickWon));
    }

    if (previous is not { } started || before.Player(playerId) is not { } player)
      return;

    var elapsed = now - started.At;
    if (started.AfterTrickWon && player.Bot is null)
      elapsed -= TakenTrickAnimation;

    var tags = new TagList
    {
      { "actor", player.Bot is null ? "human" : "bot" },
      { "stage", stage },
      { "bot_level", BotLevelTag(player.Bot) },
    };

    if (stage == "play" && before.CurrentTrick is { } trick)
    {
      tags.Add("trick_number", before.TricksTaken.Count + 1);
      tags.Add("is_lead", trick.Plays.Count == 0 ? "true" : "false");
      tags.Add("forced", trick.LegalPlays(before.Hands[player.Seat]).Count == 1 ? "true" : "false");
    }

    _duration.Record(Math.Max(0.0, elapsed.TotalMilliseconds), tags);
  }

  private void SetClock(int gameId, TurnClock entry)
  {
    lock (_gate)
      SetClockLocked(gameId, entry);
  }

  private void SetClockLocked(int gameId, TurnClock entry)
  {
    if (_clocks.Count >= MaxEntries && !_clocks.ContainsKey(gameId))
    {
      foreach (var stale in _clocks.Where(c => entry.At - c.Value.At >= StaleAfter).Select(c => c.Key).ToList())
        _clocks.Remove(stale);
    }

    _clocks[gameId] = entry;
  }

  private void ClearClock(int gameId)
  {
    lock (_gate)
      _clocks.Remove(gameId);
  }

  private static bool IsTurnStage(GameStage stage) => stage is
    GameStage.Bidding or GameStage.SelectingTrump or GameStage.Exchanging or GameStage.Playing;

  private static string BotLevelTag(BotLevel? level) => level switch
  {
    BotLevel.Easy => "easy",
    BotLevel.Medium => "medium",
    BotLevel.Hard => "hard",
    _ => "none",
  };

  public void Dispose() => _meter.Dispose();

  private readonly record struct TurnClock(DateTimeOffset At, bool AfterTrickWon);
}
