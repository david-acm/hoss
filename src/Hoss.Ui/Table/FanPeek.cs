namespace Hoss.Ui.Table;

/// <summary>A calm moment the page waits out before the fan peeks; then it asks <see cref="FanPeek.Ends"/>.</summary>
public sealed record FanPeekWait(int Number, TimeSpan For);

/// <summary>
/// The reaction fan's one-time peek (<see cref="ReactionHint"/>) on this screen. This device's memory is read once the player
/// can react. While the peek is due, a calm table starts a wait and anything else calls it off; when the wait ends on a table
/// still calm, the fan peeks, then tucks back for good.
/// <para>
/// It keeps no clock and no memory. The page says whether the table is calm, waits, and reads and writes the device's memory
/// (<see cref="ReactionHintMemory"/>).
/// </para>
/// </summary>
public sealed class FanPeek
{
  private bool _asked;
  private bool _left;
  private int _waits;
  private FanPeekWait? _wait;

  public ReactionPeek State { get; private set; }

  /// <summary>Whether to read this device's memory now: true once, as soon as the player can react.</summary>
  public bool AsksMemory(bool canReact)
  {
    if (_asked || !canReact)
      return false;
    _asked = true;
    return true;
  }

  /// <summary>The memory's answer: the fan has peeked on this device, or its peek is still to come.</summary>
  public void Read(bool seen) => State = seen ? ReactionPeek.Seen : ReactionPeek.Due;

  /// <summary>
  /// Takes the table as it is now, a repeat included, and answers the wait it starts, if any. A table that is no longer calm
  /// (your move came) calls the wait off, and tucks a peek back at once.
  /// </summary>
  public FanPeekWait? Follow(bool calm)
  {
    if (!calm)
      TuckBack();
    if (_left || !calm || State != ReactionPeek.Due)
    {
      _wait = null;
      return null;
    }
    return _wait is null ? _wait = new(++_waits, ReactionHint.Wait) : null;
  }

  /// <summary>
  /// <paramref name="wait"/> is over: whether the fan may peek now. False when it was called off meanwhile, or the table is not
  /// calm. If something is still moving or said, the page follows the table again, which waits once more.
  /// </summary>
  public bool Ends(FanPeekWait wait, bool calm)
  {
    if (wait != _wait)
      return false;
    _wait = null;
    return calm && State == ReactionPeek.Due;
  }

  /// <summary>The device has written the peek down: shows it, unless the table changed meanwhile. True when it shows.</summary>
  public bool Show(bool calm)
  {
    if (calm)
      State = ReactionPeek.Now;
    return calm;
  }

  /// <summary>The peek ends: its time is over, or the player tapped it. False when the fan isn't peeking.</summary>
  public bool TuckBack()
  {
    if (State != ReactionPeek.Now)
      return false;
    State = ReactionPeek.Seen;
    return true;
  }

  /// <summary>The player leaves the table: a wait still running does nothing when it ends, and no other starts.</summary>
  public void Leave() => (_left, _wait) = (true, null);
}
