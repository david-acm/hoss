using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>Where a scored hand's summary is on this screen.</summary>
public enum SummaryPhase
{
  /// <summary>None: no hand scored yet, or its summary was closed, or the next deal overtook it.</summary>
  Gone,

  /// <summary>Not up yet: the hand's last trick is still going to its winner, or a big win celebrates.</summary>
  Waiting,

  Open,

  /// <summary>The next hand is dealt: it fades out as it was.</summary>
  Closing,
}

/// <summary>What happens at the end of a <see cref="HandEndWait"/>.</summary>
public enum HandEndStep
{
  OpenSummary,
  RemoveSummary,
  ShowGameWon,
}

/// <summary>
/// A wait the page starts: <paramref name="Then"/> happens after <paramref name="For"/>, unless the table has moved on.
/// <paramref name="Number"/> is the hand it is for (the game, for <see cref="HandEndStep.ShowGameWon"/>).
/// </summary>
public sealed record HandEndWait(HandEndStep Then, int Number, TimeSpan For);

/// <summary>
/// The end of a hand on one screen. The last trick goes to its winner first, when the hand ended in front of the player;
/// then the summary opens, or the game-won screen takes the table's place (issue 467). The summary opens once per scored
/// hand and stays until the player closes it or the next deal fades it out.
/// <para>
/// It keeps no clock. <see cref="Follow"/> takes each view and answers the wait it starts, if any; the page waits that
/// long, then calls <see cref="CarryOn"/>. What the summary says is <see cref="HandSummary"/>'s.
/// </para>
/// </summary>
public sealed class HandEnd
{
  private TableView? _seen;
  private int? _gameWon;
  private bool _summaryWaits;
  private bool _summaryCloses;
  private bool _closesAsContinue;

  /// <summary>The last scored hand seen here, also once its summary is gone.</summary>
  public int? Hand { get; private set; }

  /// <summary>That hand's summary, from its scoring (it may still be waiting to open) until it is gone.</summary>
  public HandSummary? Summary { get; private set; }

  public SummaryPhase Phase =>
    Summary is null ? SummaryPhase.Gone
    : _summaryWaits ? SummaryPhase.Waiting
    : _summaryCloses ? SummaryPhase.Closing
    : SummaryPhase.Open;

  /// <summary>The summary is over the table, fading out included.</summary>
  public bool SummaryShows => Phase is SummaryPhase.Open or SummaryPhase.Closing;

  /// <summary>Everyone else has read the summary: the dealer may deal before its cool-down ends.</summary>
  public bool Unlocked { get; private set; }

  /// <summary>The game is won, but its last trick is still going to its winner: the table stays.</summary>
  public bool GameWonWaits { get; private set; }

  /// <summary>
  /// The shouts wait for the last trick. A summary the next deal overtook leaves this on until the next hand is scored.
  /// </summary>
  public bool ShoutsWait => _summaryWaits || GameWonWaits;

  /// <summary>
  /// The scores count up after the last trick. Kept once the summary is open: a count must not change its timing mid-way.
  /// </summary>
  public bool CountsAfterTrick { get; private set; }

  /// <summary>The summary's button reads CONTINUE (someone else deals), not NEXT HAND. A closing one keeps the word it had.</summary>
  public bool Continues(TableView view) =>
    _summaryCloses ? _closesAsContinue : view.Stage == GameStage.ReadyToDeal && !view.IsDealer;

  /// <summary>Takes the view now on the table, a repeat included, and answers the wait it starts, if any.</summary>
  public HandEndWait? Follow(TableView? view, StageTiming timing)
  {
    var before = _seen;
    _seen = view;
    if (view is null)
      return null;

    var trickGoes = before is { Stage: GameStage.Playing } && view.Game.LastTrick is not null;
    return view.Stage switch
    {
      GameStage.ReadyToDeal when view.Game.LastHand is { } hand && hand.HandNumber != Hand => HandScored(view, hand.HandNumber, trickGoes, timing),
      GameStage.Finished when view.Game.GameId != _gameWon => GameWon(view.Game.GameId, trickGoes, timing),
      GameStage.ReadyToDeal or GameStage.Finished or GameStage.Lobby => null,
      _ when Phase is SummaryPhase.Waiting or SummaryPhase.Open && view.Game.HandNumber != Hand => NextHandDealt(before, timing),
      _ => null,
    };
  }

  /// <summary>Whether <paramref name="wait"/> still has something to do: a newer hand, a deal or a tap may have settled it.</summary>
  public bool StillDue(HandEndWait wait) => wait.Then switch
  {
    HandEndStep.OpenSummary => wait.Number == Hand && Summary is not null,
    HandEndStep.RemoveSummary => wait.Number == Hand && Phase == SummaryPhase.Closing,
    _ => wait.Number == _gameWon && GameWonWaits,
  };

  /// <summary>The wait is over: does its step, if it is still due.</summary>
  public void CarryOn(HandEndWait wait)
  {
    if (!StillDue(wait))
      return;
    if (wait.Then == HandEndStep.OpenSummary)
      OpenSummary();
    else if (wait.Then == HandEndStep.RemoveSummary)
      CloseSummary();
    else
      GameWonWaits = false;
  }

  /// <summary>Opens a waiting summary; one the next deal overtook stays gone.</summary>
  public void OpenSummary() => _summaryWaits = false;

  /// <summary>Takes the summary away at once (its button, or the end of its fade).</summary>
  public void CloseSummary()
  {
    Summary = null;
    _summaryCloses = false;
  }

  /// <summary>Everyone else has read <paramref name="hand"/>'s summary. False for any hand but the last one scored.</summary>
  public bool Unlock(int hand)
  {
    if (hand != Hand)
      return false;
    Unlocked = true;
    return true;
  }

  private HandEndWait? HandScored(TableView view, int hand, bool trickGoes, StageTiming timing)
  {
    Hand = hand;
    Summary = HandSummary.For(view);
    Unlocked = false;
    _summaryCloses = false;
    _summaryWaits = CountsAfterTrick = trickGoes;
    return trickGoes ? new(HandEndStep.OpenSummary, hand, timing.Cards.LastTakenTrick) : null;
  }

  private HandEndWait? GameWon(int game, bool trickGoes, StageTiming timing)
  {
    _gameWon = game;
    GameWonWaits = CountsAfterTrick = trickGoes;
    return trickGoes ? new(HandEndStep.ShowGameWon, game, timing.Cards.LastTakenTrick) : null;
  }

  /// <summary>An open summary fades out so the deal plays in the clear; one still waiting never opens.</summary>
  private HandEndWait? NextHandDealt(TableView? before, StageTiming timing)
  {
    if (Phase == SummaryPhase.Waiting)
    {
      Summary = null;
      return null;
    }

    _summaryCloses = true;
    _closesAsContinue = before is not { IsDealer: true };
    return new(HandEndStep.RemoveSummary, Hand!.Value, timing.Quick);
  }
}
