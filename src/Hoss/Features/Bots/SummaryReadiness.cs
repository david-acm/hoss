using Hoss.Domain;
using Hoss.Features.SummaryReady;

namespace Hoss.Features.Bots;

/// <summary>
/// Ephemeral per-game hand-summary readiness tracker (in memory only, never stored).
/// </summary>
public sealed class SummaryReadiness(TimeProvider clock)
{
  private readonly TimeProvider _clock = clock;

  public SummaryDismissOutcome RecordDismiss(HossGame? game, PlayerId playerId, string? seatToken, int handNumber) =>
    throw new NotImplementedException();

  public Task WaitForDealDelayAsync(int gameId, int handNumber, TimeSpan delay, CancellationToken ct) =>
    throw new NotImplementedException();
}
