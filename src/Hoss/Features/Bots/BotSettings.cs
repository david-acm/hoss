namespace Hoss.Features.Bots;

/// <summary>
/// The <c>Bots</c> configuration section: how long a bot waits before it moves, so people can follow the
/// table: a random time between <see cref="MoveDelayMin"/> and <see cref="MoveDelayMax"/> (1.1–1.5 s), drawn
/// by <see cref="BotPace"/>. Dealing after a scored hand waits longer, so the hand summary can be read. 0 in the tests.
/// </summary>
public sealed class BotSettings
{
  public const string Section = "Bots";

  public TimeSpan MoveDelayMin { get; set; } = TimeSpan.FromMilliseconds(1100);

  public TimeSpan MoveDelayMax { get; set; } = TimeSpan.FromMilliseconds(1500);

  /// <summary>
  /// The older single setting, kept so <c>Bots:MoveDelay</c> still works: setting it makes the move delay fixed
  /// (min = max = the value). Reads that fixed delay, or null while the range is open.
  /// </summary>
  public TimeSpan? MoveDelay
  {
    get => MoveDelayMin == MoveDelayMax ? MoveDelayMin : null;
    set
    {
      if (value is { } fixedDelay)
        MoveDelayMin = MoveDelayMax = fixedDelay;
    }
  }

  /// <summary>
  /// The deal after a scored hand: the last trick's collect (~2.2 s), the 3 s completed-hand felt dwell, and the
  /// 7 s hand summary cool-down (HandSummaryModal.CoolDown in Hoss.Ui), with room to spare, so a bot dealer never
  /// cuts the dwell or summary short. Wakes early when all seated humans dismiss the summary (<see cref="SummaryReadiness"/>).
  /// </summary>
  public TimeSpan DealDelay { get; set; } = TimeSpan.FromSeconds(15);

  /// <summary>Stub (red).</summary>
  public TimeSpan FirstBidDelay { get; set; }

  /// <summary>Stub (red).</summary>
  public TimeSpan RevealDelay { get; set; }
}
