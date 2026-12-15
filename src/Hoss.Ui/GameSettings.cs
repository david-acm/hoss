namespace Hoss.Ui;

/// <summary>
/// The player's table settings, per circuit (scoped): switched in the settings sheet
/// (Components/SettingsSheet, the gear in the top-right corner) and, for Sound, by the corner's sound button. Components re-render
/// on <see cref="Changed"/>.
/// </summary>
public sealed class GameSettings
{
  /// <summary>
  /// Soft sounds for the cards, tricks, bids, your move and the one success / fail of a hand or game
  /// (hoss-feedback.js, docs/sound-and-haptics.md). On until the player turns it off; an iPhone's ring/silent switch
  /// mutes it (an ambient audio session), and vibration goes on regardless.
  /// </summary>
  public bool Sound { get; private set; } = true;

  /// <summary>Guided mode: cards you can't play are faded, lowered and locked (standard: dimmed, dashed, hint on tap).</summary>
  public bool Guided { get; private set; }

  /// <summary>Reactions: short shouts from the table ("Aha!", "Set!") when something happens.</summary>
  public bool Reactions { get; private set; } = true;

  /// <summary>On a touch phone: a light tap per card landing (your dealt cards, every card played), your move, a win or a loss (hoss-feedback.js).</summary>
  public bool Vibration { get; private set; } = true;

  /// <summary>
  /// Background music, one quiet tune per theme (hoss-music.js, docs/sound-and-haptics.md): on the landing page, the
  /// lobby and the table. Off until the player turns it on; its own switch, independent of Sound.
  /// </summary>
  public bool Music { get; private set; }

  public event Action? Changed;

  public void SetMusic(bool on)
  {
    Music = on;
    Changed?.Invoke();
  }

  public void SetVibration(bool on)
  {
    Vibration = on;
    Changed?.Invoke();
  }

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

  /// <summary>The corner's one-tap mute: silences everything (not yet).</summary>
  public void Mute() => throw new NotImplementedException();

  /// <summary>The corner's unmute: brings back what was on before <see cref="Mute"/> (not yet).</summary>
  public void Unmute() => throw new NotImplementedException();

  public void SetGuided(bool on)
  {
    Guided = on;
    Changed?.Invoke();
  }
}
