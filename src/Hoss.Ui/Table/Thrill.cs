namespace Hoss.Ui.Table;

/// <summary>
/// How the background music feels at the table (issue 372, docs/sound-and-haptics.md#thrilling-moments): hoss-music.js
/// shifts the tune it plays (its level, a low-pass and a quiet drone in its key) to match.
/// </summary>
public enum Mood
{
  /// <summary>The tune as it is.</summary>
  Calm,

  /// <summary>A lone hand, from the Hoss call to its last card: the music lifts and a low drone comes in under it.</summary>
  Hoss,

  /// <summary>A Double Hoss, from the overcall to its last card: lifted a little more, the drone pulsing.</summary>
  DoubleHoss,

  /// <summary>The last trick with the hand still in the balance: the tune muffled, the drone pulsing quickly.</summary>
  Brink,
}

/// <summary>The music shifting to <see cref="Mood"/>, <see cref="At"/> after the change is on screen.</summary>
public sealed record Shift(Mood Mood, TimeSpan At);

/// <summary>
/// The table's thrilling moments (issue 372), read from one view: a lone hand under way, and the last trick on the line.
/// <see cref="TableCues"/> compares the moods of the view before and after a change and shifts the music when they differ.
/// </summary>
public static class Thrill
{
  /// <summary>The music's mood for a table (not yet written: its tests come first).</summary>
  public static Mood MoodOf(TableView view) => throw new NotImplementedException();

  /// <summary>The hand's last trick is being played and decides it (not yet written).</summary>
  public static bool OnTheLine(TableView view) => throw new NotImplementedException();

  /// <summary>The hand's last card was one that decided it (not yet written).</summary>
  public static bool Decides(TableView before) => throw new NotImplementedException();
}
