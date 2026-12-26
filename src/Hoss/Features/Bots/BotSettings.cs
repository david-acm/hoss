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
  /// The deal after a scored hand: the last trick's collect (~2.2 s, held 1 s longer than other tricks:
  /// CardMotion.LastTrickLinger in Hoss.Ui), and the 7 s hand summary cool-down (HandSummaryModal.CoolDown in Hoss.Ui),
  /// with room to spare, so a bot dealer never cuts the last trick or the summary short. Wakes early when all seated humans dismiss the summary (<see cref="SummaryReadiness"/>).
  /// </summary>
  public TimeSpan DealDelay { get; set; } = TimeSpan.FromSeconds(15);

  /// <summary>
  /// Added to the bot's move delay before the first bid of a hand: the page holds the bidding until the dealt cards
  /// have landed (the slower theme, wood: 23 deal steps of 49 ms and a 416 ms flight, about 1.55 s) and the table has
  /// rested a second (StageTiming.DealSettled in Hoss.Ui), so the bot starts thinking only once the bidding is on
  /// screen and nobody sees a bid while the cards are still flying (#352).
  /// </summary>
  public TimeSpan FirstBidDelay { get; set; } = TimeSpan.FromMilliseconds(2600);

  /// <summary>
  /// Added too before the first bid of a game whose first hand a bot dealt: the page held that deal back behind the
  /// pairing reveal (about 2.24 s on wood, 1.65 s on neon), which starts as the table opens, a move delay (1.1-1.5 s)
  /// before the bot dealt: about what is left of it. A bid that still comes early is held by the page until the deal
  /// has landed. A person deals only once their reveal is over, so their first hand never waits for it.
  /// </summary>
  public TimeSpan RevealDelay { get; set; } = TimeSpan.FromMilliseconds(1000);

  /// <summary>
  /// How long after a Hoss an opponent who has not answered it passes: the 3 s the table shows
  /// (<see cref="Domain.BidRules.HossAnswerTime"/>) and half a second more, for the Hoss to reach a phone and the answer to
  /// come back. The bots answer well inside it. 0 sets no limit (the tests' hosts).
  /// </summary>
  public TimeSpan HossAnswerTime { get; set; } = Domain.BidRules.HossAnswerTime + TimeSpan.FromMilliseconds(500);
}
