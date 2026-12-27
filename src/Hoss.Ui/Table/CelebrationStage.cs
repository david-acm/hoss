using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>
/// The special celebrations' turn on one screen (<see cref="Celebrations"/> picks them). A big win's plays over the felt
/// where the summary would have opened, once the hand's last trick has gone, and the summary opens after it. The game's
/// plays on the game-won screen. Never on a first look or a catch-up. It keeps no clock: <see cref="Follow"/> takes each
/// view with the wait <see cref="HandEnd"/> answered for it, and <see cref="Start"/> is called when that wait is over.
/// </summary>
public sealed class CelebrationStage
{
  private TableView? _seen;
  private CelebrationCue? _waiting;
  private string? _last;
  private bool _gameDone;

  /// <summary>The big win's celebration playing over the felt, or null.</summary>
  public CelebrationCue? OnTheFelt { get; private set; }

  /// <summary>The won game's celebration, for the game-won screen, or null. Kept once it has played.</summary>
  public CelebrationCue? ForTheGame { get; private set; }

  /// <summary>The view before the big win was scored: the table's shouts wait on it until the celebration is over.</summary>
  public TableView? ShoutsHeldOn { get; private set; }

  /// <summary>No big win plays or waits for its turn.</summary>
  public bool FeltIsFree => OnTheFelt is null && _waiting is null;

  /// <summary>The won game's celebration is over, or there was none.</summary>
  public bool GameIsDone => ForTheGame is null || _gameDone;

  /// <summary>
  /// Takes the view now on the table, a repeat included. <paramref name="wait"/> is what <see cref="HandEnd.Follow"/>
  /// answered for it: a big win celebrates only when its summary waits, so when the hand ended in front of the player.
  /// </summary>
  public void Follow(TableView? view, HandEndWait? wait, bool reactions)
  {
    var before = _seen;
    _seen = view;
    if (_waiting is { } old && view is not null && !IsStillNews(old, view))
      (_waiting, ShoutsHeldOn) = (null, null);
    if (view is null || !reactions || Celebrations.For(before, view, _last) is not { } cue)
      return;

    if (Celebrations.GameWins.Contains(cue.Name))
      ForTheGame = cue;
    else if (IsFor(cue, wait))
      (_waiting, ShoutsHeldOn) = (cue, before);
    else
      return;
    _last = cue.Name;
  }

  /// <summary>The hand's last trick has gone: starts the big win's celebration, if <paramref name="wait"/> was for one.</summary>
  public bool Start(HandEndWait wait)
  {
    if (!IsFor(_waiting, wait))
      return false;
    (OnTheFelt, _waiting) = (_waiting, null);
    return true;
  }

  /// <summary>The big win's celebration is over (its time, or a tap): the shouts carry on.</summary>
  public void Done()
  {
    OnTheFelt = null;
    ShoutsHeldOn = null;
  }

  /// <summary>The won game's celebration is over (its time, or a tap).</summary>
  public void GameDone() => _gameDone = true;

  /// <summary>Its hand is the last one scored, or the next one was just dealt. Later than that, it is a catch-up.</summary>
  private static bool IsStillNews(CelebrationCue cue, TableView view) => view.Stage switch
  {
    GameStage.ReadyToDeal => view.Game.LastHand?.HandNumber == cue.Hand,
    GameStage.Bidding => view.Game.HandNumber == cue.Hand + 1,
    _ => false,
  };

  private static bool IsFor(CelebrationCue? cue, HandEndWait? wait) =>
    cue is not null && wait is { Then: HandEndStep.OpenSummary } && wait.Number == cue.Hand;
}
