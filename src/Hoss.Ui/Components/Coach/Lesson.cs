using Hoss.Features.Usage;
using Hoss.Ui.Table;

namespace Hoss.Ui.Components;

/// <summary>
/// One LEARN TO PLAY lesson on the table page: which steps are taken, the step on screen, and the lesson hold. The step
/// is the coach's (<see cref="Coach"/>, pure); this keeps it as worded when it came, drops it once its moment has passed
/// (an action step when the move is made), reports each step once as a usage event, and while a step that covers the
/// felt is up (the trump ladder), or while the learner answers a Hoss (which has a time limit at any other table), asks the
/// server to hold the table (<see cref="GameHubClient.HoldForLessonAsync"/>),
/// letting them go when it ends, on SKIP or when the page closes. Nothing is remembered: a new lesson starts over.
/// </summary>
public sealed class Lesson(GameSession session, VisitUsage usage, GameHubClient hub, int gameId)
{
  private readonly HashSet<CoachTip> _seen = [];
  private readonly HashSet<CoachTip> _reported = [];
  private static readonly object AnsweringAHoss = new();   // a hold with no step of its own: the learner's time is not limited
  private object? _heldFor;

  /// <summary>The step on screen, or null.</summary>
  public CoachLine? Line { get; private set; }

  /// <summary>
  /// Follows the table: drops a step whose moment has passed and, unless <paramref name="paused"/> (the hand summary is
  /// over the table), puts up the next one that is due. Returns the step to show.
  /// </summary>
  public CoachLine? Follow(TableView view, bool paused)
  {
    if (Line is { } on && !Coach.Fits(on.Tip, view, _seen))
    {
      _seen.Add(on.Tip);
      Line = null;
    }
    if (!paused)
      Line ??= Coach.Next(view, _seen);
    if (Line is { } line && _reported.Add(line.Tip))
      _ = usage.SendUsageAsync(CoachBubble.UsageOf(line.Tip));
    Hold(view.AnswersAHoss ? AnsweringAHoss : Line is { HoldsBots: true } holding && !paused ? holding.Tip : null);
    return paused ? null : Line;
  }

  /// <summary>
  /// GOT IT / NEXT on step <paramref name="tip"/>: the next step that is due. True when it was the last step (PLAY ON):
  /// the lesson is over. A tap on a step that is no longer up (the table moved on and another step took its place before
  /// the tap arrived) changes nothing: the step now up has not been seen yet.
  /// </summary>
  public bool Dismiss(TableView view, CoachTip tip)
  {
    if (Line is not { } line || line.Tip != tip)
      return false;
    _seen.Add(line.Tip);
    Line = null;
    if (line.Last)
    {
      _ = usage.SendUsageAsync(UsageEvent.LearnFinished);
      End();
      return true;
    }
    Follow(view, paused: false);
    return false;
  }

  /// <summary>SKIP.</summary>
  public void Skip()
  {
    _ = usage.SendUsageAsync(UsageEvent.LearnSkipped);
    End();
  }

  /// <summary>The lesson is over or the page closes: the bots go on.</summary>
  public void End()
  {
    Line = null;
    Hold(null);
  }

  /// <summary>Holds the table for <paramref name="reason"/>, a step or the answer to a Hoss (each asks again, so each gets its own minute), or lets it go.</summary>
  private void Hold(object? reason)
  {
    if (Equals(reason, _heldFor) || session.PlayerId is not { } playerId)
      return;
    var hold = reason is not null;
    _heldFor = reason;
    _ = hub.HoldForLessonAsync(gameId, playerId, session.Token, hold);
  }
}
