namespace Hoss.Ui;

/// <summary>
/// The player's table settings, per circuit (scoped): switched in the game info sheet. Components re-render
/// on <see cref="Changed"/>.
/// </summary>
public sealed class GameSettings
{
  /// <summary>A short tone when it becomes your move (hoss-turn-cue.js; a phone also buzzes briefly either way).</summary>
  public bool Sound { get; private set; } = true;

  /// <summary>Guided mode: cards you can't play are faded, lowered and locked (standard: dimmed, dashed, hint on tap).</summary>
  public bool Guided { get; private set; }

  /// <summary>Reactions: short shouts from the table ("Aha!", "Set!") when something happens.</summary>
  public bool Reactions { get; private set; } = true;

  /// <summary>Not implemented yet.</summary>
  public bool Vibration => throw new NotImplementedException();

  public event Action? Changed;

  public void SetVibration(bool on) => throw new NotImplementedException();

  public void SetSound(bool on)
  {
    Sound = on;
    Changed?.Invoke();
  }

  public void SetReactions(bool on)
  {
    Reactions = on;
    Changed?.Invoke();
  }

  public void SetGuided(bool on)
  {
    Guided = on;
    Changed?.Invoke();
  }
}
