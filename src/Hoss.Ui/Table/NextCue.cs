namespace Hoss.Ui.Table;

/// <summary>
/// What the table plays next (<see cref="TableCues"/>): the cue of the last change, held until that change is on screen, so
/// its taps and sounds start with the animations they follow. One change, one cue: a catch-up plays only its latest moment.
/// It keeps no clock: the page says what time it is, and takes the cue once it has drawn the change.
/// </summary>
public sealed class NextCue
{
  private TableCue? _table;

  /// <summary>The released deal's cue, kept apart from the table's own so a move landing before it plays can't replace it.</summary>
  private TableCue? _released;

  private DateTimeOffset? _collectEnds;

  /// <summary>A taken trick is still on its way to its winner.</summary>
  public bool Collecting(DateTimeOffset now) => now < _collectEnds;

  /// <summary>
  /// The table changed from <paramref name="before"/> (null: it has just opened) to <paramref name="view"/>. While the pairing
  /// reveal hides the hand (<paramref name="held"/>) nothing plays: the deal and your move do as it is released (issue 444).
  /// </summary>
  public void Follow(TableView? before, TableView? view, CueTiming timing, DateTimeOffset now, bool held)
  {
    if (view is null)
      return;
    // A new lead lands only once the trick being collected is on its way out.
    var leadWait = _collectEnds - timing.Cards.Collect / 2 - now is { } wait && wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
    var cue = TableCues.For(before, view, timing, leadWait);
    if (cue.CollectEnds is { } collected)
      _collectEnds = now + collected;
    if (!held && !cue.IsEmpty)
      _table = cue;
  }

  /// <summary>The pairing reveal is over: the deal it held back flies in now, with its taps.</summary>
  public void ReleaseDeal(TableView view, CueTiming timing)
  {
    if (TableCues.ReleasedDeal(view, timing) is { IsEmpty: false } cue)
      _released = cue;
  }

  /// <summary>
  /// The change is on screen: what to play with it, once, or null. The released deal's cue and the table's go out together, so
  /// their taps are merged as one cue's would be.
  /// </summary>
  public TableCue? Take()
  {
    var cue = _released is not null && _table is not null ? _released.With(_table) : _released ?? _table;
    (_released, _table) = (null, null);
    return cue;
  }
}
