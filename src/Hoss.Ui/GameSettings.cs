namespace Hoss.Ui;

/// <summary>
/// The player's table settings, per circuit (scoped): switched in the settings sheet
/// (Components/SettingsSheet, the gear in the top-right corner) and, for Sound and Music together, by the corner's sound
/// button (<see cref="Mute"/> / <see cref="Unmute"/>). Components re-render on <see cref="Changed"/>.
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
  /// lobby and the table. On until the player turns it off (owner's decision; it starts on the player's first tap, as
  /// browsers require); its own switch, independent of Sound. An iPhone's ring/silent switch mutes it like the sounds:
  /// it plays through the same ambient audio session.
  /// </summary>
  public bool Music { get; private set; } = true;

  /// <summary>
  /// Whether this device's stored choices (Layout/SettingsKeeper) have been read back and applied. Until then the
  /// switches hold the defaults, so the music waits for it: a player who turned Music off never hears it start.
  /// </summary>
  public bool Recalled { get; private set; }

  /// <summary>Layout/SettingsKeeper: the stored choices are applied (or there were none to read).</summary>
  public void MarkRecalled()
  {
    if (Recalled)
      return;
    Recalled = true;
    Changed?.Invoke();
  }

  public event Action? Changed;

  // What Sound and Music were when the corner's button muted them, so its next tap brings back exactly that. Per circuit,
  // never stored: a reload remembers only the switches themselves (hoss-settings), and the next tap turns Sound on.
  private (bool Sound, bool Music)? _beforeMute;

  public void SetMusic(bool on)
  {
    _beforeMute = null;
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
    _beforeMute = null;
    Sound = on;
    Changed?.Invoke();
  }

  public void SetReactions(bool on)
  {
    Reactions = on;
    Changed?.Invoke();
  }

  /// <summary>
  /// The corner's one-tap mute: the game's sounds and the music off together (one <see cref="Changed"/>), remembering
  /// what was on for <see cref="Unmute"/>. Vibration is no sound and keeps its own switch.
  /// </summary>
  public void Mute()
  {
    _beforeMute = (Sound, Music);
    Sound = false;
    Music = false;
    Changed?.Invoke();
  }

  /// <summary>
  /// The corner's unmute: the sounds back on, and the music back on only if it was on before <see cref="Mute"/>. With no
  /// mute to undo (a switch flipped by hand since, or a reload) only the sounds come back.
  /// </summary>
  public void Unmute()
  {
    var music = _beforeMute is { Music: true } || Music;
    _beforeMute = null;
    Sound = true;
    Music = music;
    Changed?.Invoke();
  }

  public void SetGuided(bool on)
  {
    Guided = on;
    Changed?.Invoke();
  }
}
