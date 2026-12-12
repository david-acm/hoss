namespace Hoss.Ui;

/// <summary>
/// The player's table settings, per circuit (scoped): switched in the game info sheet. Components re-render
/// on <see cref="Changed"/>.
/// </summary>
public sealed class GameSettings
{
  /// <summary>A short cue when it becomes your turn. The switch is in place; the cue itself comes later.</summary>
  public bool Sound { get; private set; } = true;

  /// <summary>Guided mode: cards you can't play are faded, lowered and locked (standard: dimmed, dashed, hint on tap).</summary>
  public bool Guided { get; private set; }

  #pragma warning disable CS0067 // red stub
  public event Action? Changed;
#pragma warning restore CS0067

  public void SetSound(bool on)
  {
    throw new NotImplementedException();
  }

  public void SetGuided(bool on)
  {
    throw new NotImplementedException();
  }
}
