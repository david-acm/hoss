namespace Hoss.Ui;

/// <summary>
/// Who keeps the device's screen from turning itself off during a game (Components/ScreenAwake, docs/away.md: a phone that locks
/// itself while the others play would count as leaving). On the web the browser does, where it can (hoss-awake.js,
/// <c>navigator.wakeLock</c>). A host with a switch of its own (the iOS app) passes <paramref name="keepOn"/>.
/// </summary>
public sealed class ScreenLock(Action<bool>? keepOn = null)
{
  private int _holds;

  /// <summary>The host keeps the screen on; the browser is not asked.</summary>
  public bool Native => keepOn is not null;

  /// <summary>One more table wants the screen on.</summary>
  public void Hold()
  {
    if (Interlocked.Increment(ref _holds) == 1)
      keepOn?.Invoke(true);
  }

  /// <summary>One table less: with none left, the screen turns off as the player has set it.</summary>
  public void Release()
  {
    if (Interlocked.Decrement(ref _holds) == 0)
      keepOn?.Invoke(false);
  }
}
