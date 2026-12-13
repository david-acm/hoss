using Hoss.Domain;
using Hoss.Ui.Theme;

namespace Hoss.Ui.Table;

/// <summary>The table's sounds, synthesized in hoss-feedback.js (no audio files).</summary>
public enum Sound
{
  /// <summary>A soft flick as one of your dealt cards lands.</summary>
  Deal,

  /// <summary>A card landing on the felt.</summary>
  Card,

  /// <summary>A soft sweep as a taken trick is gathered to its winner.</summary>
  Collect,

  /// <summary>A wooden tok as a bid is placed.</summary>
  Bid,

  /// <summary>One light chime as the score lands.</summary>
  Count,

  /// <summary>The one success sound: your team took it (a trick worth a shout, a hand, the game).</summary>
  Success,

  /// <summary>The one fail sound: a set, a lost hand or game.</summary>
  Fail,

  /// <summary>Your move.</summary>
  Turn,
}

/// <summary>The vibration patterns (navigator.vibrate), defined in hoss-feedback.js.</summary>
public enum Pattern
{
  /// <summary>One light tap as one of your dealt cards lands.</summary>
  Deal,

  /// <summary>One light tap as a card lands on the felt.</summary>
  Card,

  /// <summary>Your move: waiting for your input.</summary>
  Turn,

  /// <summary>Your team won the game: a rising pattern.</summary>
  Win,

  /// <summary>Your team lost the game: one longer buzz.</summary>
  Loss,
}

/// <summary>How a reaction sounds for the viewer.</summary>
public enum Outcome
{
  None,
  Success,
  Fail,
}

/// <summary>A sound, <see cref="At"/> after the change is on screen.</summary>
public sealed record Tone(Sound Sound, TimeSpan At);

/// <summary>A vibration, <see cref="At"/> after the change is on screen.</summary>
public sealed record Buzz(Pattern Pattern, TimeSpan At);

/// <summary>What one change of the table sounds and feels like; <see cref="CollectEnds"/> is when a trick it took is gone.</summary>
public sealed record TableCue(IReadOnlyList<Tone> Tones, IReadOnlyList<Buzz> Buzzes, TimeSpan? CollectEnds = null)
{
  public static TableCue None { get; } = new([], []);

  public bool IsEmpty => Tones.Count == 0 && Buzzes.Count == 0;
}

/// <summary>The theme's timings the cues follow: the same tokens the card motion and the deal animate with.</summary>
public sealed record CueTiming(CardMotion Cards, TimeSpan DealStep, TimeSpan DealFlight, TimeSpan Count)
{
  public static CueTiming For(HossTheme theme) => throw new NotImplementedException();
}

/// <summary>
/// The sounds and vibrations of a change, read from the view on screen and the next one (like the motion and the
/// reactions; never from server events). One moment per change, so a reload or reconnect that catches up many
/// changes plays at most the latest one.
/// </summary>
public static class TableCues
{
  /// <summary>Taps closer than this are merged into one.</summary>
  public static readonly TimeSpan MinTapGap = TimeSpan.FromMilliseconds(40);

  /// <summary>The cue for <paramref name="after"/> replacing <paramref name="before"/>; <paramref name="leadWait"/> is how long a new lead still waits for a trick being collected.</summary>
  public static TableCue For(TableView? before, TableView after, CueTiming timing, TimeSpan leadWait = default) =>
    throw new NotImplementedException();

  /// <summary>How a reaction sounds for a viewer on team <paramref name="us"/>.</summary>
  public static Outcome OutcomeOf(Reaction reaction, Team us) => throw new NotImplementedException();

  /// <summary>Buzzes in time order, none closer than <see cref="MinTapGap"/> to the one kept before it.</summary>
  public static IReadOnlyList<Buzz> Merge(IEnumerable<Buzz> buzzes) => throw new NotImplementedException();
}
