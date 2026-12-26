namespace Hoss.Ui.Components;

/// <summary>How a card in a hand responds to a tap.</summary>
public enum CardState
{
  /// <summary>Shown normally (playable now, or not your turn).</summary>
  Normal,

  /// <summary>Raised with the ring: on your turn the next PLAY (or a second tap) plays it; before it, the card chosen for it.</summary>
  Selected,

  /// <summary>Raised with the secondary ring: the card the lone player gives up in a Hoss swap.</summary>
  Discard,

  /// <summary>Standard mode: stays in place, lightly dimmed with a dashed edge; a tap shows a hint.</summary>
  Unplayable,

  /// <summary>Guided mode: faded, lowered and locked.</summary>
  Locked,
}
