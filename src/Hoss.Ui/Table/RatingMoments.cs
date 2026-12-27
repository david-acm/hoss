using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>A moment at the table that the App Store rating prompt goes by (<see cref="ReviewAsk"/>).</summary>
public enum RatingMoment
{
  /// <summary>A game is over, won or lost: it counts towards the games finished on this device.</summary>
  GameFinished,

  /// <summary>This player's team won the game and nothing celebrates any more: a happy moment to ask.</summary>
  GameWon,

  /// <summary>The summary of a hand this player's team made a Hoss (or Double Hoss) bid on is open: another one.</summary>
  HossMade,
}

/// <summary>
/// The moments on this screen that the rating prompt goes by (issue 303): each finished game once, one won game while the
/// screen is open, and a made Hoss once for each hand. Never mid-hand, never a happy one after a loss, and none for someone
/// watching. Whether the prompt is really asked for then is <see cref="ReviewAsk"/>'s.
/// </summary>
public sealed class RatingMoments
{
  private int? _finished;
  private bool _won;
  private (int Game, int Hand)? _hossMade;

  /// <summary>
  /// The next moment the table shows that was not answered before, or null. More than one can be due, a finished game before
  /// a won one, so the page asks until there is none.
  /// </summary>
  public RatingMoment? Next(TableView view, HandEnd end, CelebrationStage celebrations)
  {
    if (!view.Seated)
      return null;

    if (view is { Stage: GameStage.Finished, Game.Winner: { } winner } && !end.GameWonWaits)
    {
      if (_finished != view.Game.GameId)
      {
        _finished = view.Game.GameId;
        return RatingMoment.GameFinished;
      }
      if (_won || winner != view.Us || !celebrations.GameIsDone)
        return null;
      _won = true;
      return RatingMoment.GameWon;
    }

    if (view.Stage != GameStage.ReadyToDeal || end is not { Phase: SummaryPhase.Open, Summary: { Ours: true, Made: true, Big: true } summary }
        || _hossMade == (view.Game.GameId, summary.HandNumber))
      return null;
    _hossMade = (view.Game.GameId, summary.HandNumber);
    return RatingMoment.HossMade;
  }
}
