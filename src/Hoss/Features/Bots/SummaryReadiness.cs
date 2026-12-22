using Hoss.Domain;
using Hoss.Features.SummaryReady;

namespace Hoss.Features.Bots;

/// <summary>
/// Ephemeral per-game hand-summary readiness tracker (issue #349), kept in memory only (one app copy, ADR 0006):
/// nothing is stored or logged. Tracks which seated human seats have dismissed <c>HandSummaryModal</c> for a scored
/// hand. Once every waiting seated human has dismissed:
/// <list type="bullet">
///   <item>If a bot is the next dealer, <see cref="WaitForDealDelayAsync"/> returns immediately so the bot deals right away.</item>
///   <item>If a human is the next dealer, <c>GameHub</c> broadcasts <see cref="SummaryReady.ReadyMethod"/> so their NEXT HAND button unlocks early.</item>
/// </list>
/// </summary>
public sealed class SummaryReadiness(TimeProvider clock)
{
  private const int Prune = 1024;

  /// <summary>How long a hand's readiness is remembered before it can be dropped.</summary>
  internal static readonly TimeSpan KeepFor = TimeSpan.FromMinutes(2);

  /// <summary>How many games' readiness entries are held in memory.</summary>
  internal int TrackedGames
  {
    get { lock (_gate) return _entries.Count; }
  }

  private readonly Lock _gate = new();
  private readonly Dictionary<int, HandEntry> _entries = [];

  /// <summary>
  /// Records that <paramref name="playerId"/> dismissed the hand summary for <paramref name="handNumber"/> in
  /// <paramref name="game"/>. Validates seat identity and token just like <c>SeatGuard</c>.
  /// </summary>
  public SummaryDismissOutcome RecordDismiss(HossGame? game, PlayerId playerId, string? seatToken, int handNumber)
  {
    if (game?.Player(playerId) is not { IsPerson: true } seat)
      return SummaryDismissOutcome.NotSeated;
    if (!seat.Proves(seatToken))
      return SummaryDismissOutcome.SeatTokenRequired;
    if (game.Stage != GameStage.ReadyToDeal || game.HandNumber <= 0 || game.HandNumber != handNumber)
      return SummaryDismissOutcome.StaleHand;

    var gameId = game.GameId.Value;
    var dealerSeat = game.Dealer;
    var dealerIsBot = dealerSeat is { } d && game.Players.FirstOrDefault(p => p.Seat == d) is { Bot: not null };

    // When a bot deals next, every seated human has CONTINUE and can dismiss.
    // When a human deals next, their NEXT HAND is disabled during cooldown, so all OTHER seated humans must dismiss.
    var requiredSeats = game.Players
      .Where(p => p.IsPerson && (dealerIsBot || dealerSeat is null || p.Seat != dealerSeat))
      .Select(p => p.Seat.Number)
      .ToArray();

    HandEntry entry;
    bool allReady;
    lock (_gate)
    {
      entry = GetOrCreateLocked(gameId, handNumber);
      entry.DismissedSeats.Add(seat.Seat.Number);
      allReady = requiredSeats.All(s => entry.DismissedSeats.Contains(s));
    }

    if (allReady)
    {
      entry.AllReady.TrySetResult();
      return SummaryDismissOutcome.AllReady;
    }

    return SummaryDismissOutcome.Recorded;
  }

  /// <summary>
  /// Waits up to <paramref name="delay"/> before a bot dealer deals the hand after <paramref name="handNumber"/>,
  /// returning early as soon as all seated humans have dismissed the summary for that hand.
  /// </summary>
  public async Task WaitForDealDelayAsync(int gameId, int handNumber, TimeSpan delay, CancellationToken ct)
  {
    if (delay <= TimeSpan.Zero)
      return;

    HandEntry entry;
    lock (_gate)
      entry = GetOrCreateLocked(gameId, handNumber);

    if (entry.AllReady.Task.IsCompleted)
      return;

    using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
    var runsOut = Task.Delay(delay, clock, stop.Token);
    // ConfigureAwait(false): the wait never needs its caller's context to finish (#366, #367).
    await Task.WhenAny(entry.AllReady.Task, runsOut).ConfigureAwait(false);
    await stop.CancelAsync().ConfigureAwait(false);
    ct.ThrowIfCancellationRequested();
  }

  private HandEntry GetOrCreateLocked(int gameId, int handNumber)
  {
    if (_entries.TryGetValue(gameId, out var existing) && existing.HandNumber == handNumber)
      return existing;

    if (_entries.Count >= Prune)
    {
      var now = clock.GetUtcNow();
      // Completed hands, and hands nobody finished dismissing that are past their time (abandoned or left games).
      foreach (var key in _entries.Where(kv => kv.Value.AllReady.Task.IsCompleted || kv.Value.ExpiresAt <= now).Select(kv => kv.Key).ToList())
        _entries.Remove(key);
    }

    var created = new HandEntry(handNumber, clock.GetUtcNow() + KeepFor);
    _entries[gameId] = created;
    return created;
  }

  private sealed class HandEntry(int handNumber, DateTimeOffset expiresAt)
  {
    public int HandNumber { get; } = handNumber;

    /// <summary>Past this time the entry holds nothing anyone still waits on, so it may be dropped.</summary>
    public DateTimeOffset ExpiresAt { get; } = expiresAt;
    public HashSet<int> DismissedSeats { get; } = [];
    public TaskCompletionSource AllReady { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
  }
}
