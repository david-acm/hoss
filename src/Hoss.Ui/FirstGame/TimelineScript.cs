using Hoss.Domain;
using Hoss.Ui.Text;

namespace Hoss.Ui.FirstGame;

/// <summary>Who made a marble's move: a player's lane, or the line of results under them.</summary>
public enum TimelineLane
{
  You,
  Bix,
  Ada,
  Cleo,
  Result,
}

/// <summary>A hand's phases, as the timeline names them over its board.</summary>
public enum TimelinePhase
{
  Deal,
  Bid,
  Trump,
  Play,
  Points,
}

/// <summary>What the four marbles above the result go through: the operator between the lanes and the result line.</summary>
public enum TimelineOperator
{
  HighestPromise,
  BestCard,
}

/// <summary>One marble: a move in a player's lane, or what came of a column on the result line.</summary>
/// <param name="Column">Its place in time: 0 the deal, 1 the promises, 2 the boss suit, 3 to 8 the tricks, 9 the points.</param>
public sealed record TimelineMarble(TimelineLane Lane, int Column)
{
  /// <summary>"6" cards dealt, a promise ("3", "–" for a pass), "+4" points.</summary>
  public string? Text { get; init; }

  public Card? Card { get; init; }

  /// <summary>Ada's pick, the boss suit.</summary>
  public Suit? Suit { get; init; }

  /// <summary>The best of its column: ringed, while the others of a trick fade.</summary>
  public bool Best { get; init; }

  /// <summary>It started its trick.</summary>
  public bool First { get; init; }

  /// <summary>On the result line: whose it is.</summary>
  public bool? Ours { get; init; }

  public TimelinePhase Phase => PhaseAt(Column);

  public static TimelinePhase PhaseAt(int column) => column switch
  {
    0 => TimelinePhase.Deal,
    1 => TimelinePhase.Bid,
    2 => TimelinePhase.Trump,
    <= 8 => TimelinePhase.Play,
    _ => TimelinePhase.Points,
  };
}

/// <summary>The game as a ring: a lap is a hand.</summary>
/// <param name="Laps">How many laps the gold marble has run.</param>
/// <param name="Full">The full game to 31, not the quick one of four hands.</param>
public sealed record TimelineRing(int Laps, int Us, int Them, bool Full = false, bool Won = false)
{
  public int Hand => Won ? Laps : Laps + 1;
}

/// <summary>
/// One moment of the timeline: how many marbles are out, and the words. Words wait for the viewer's NEXT; a frame without its own
/// follows by itself after the last one's <paramref name="Pause"/>, under the words on screen.
/// </summary>
public sealed record TimelineFrame(Func<TimelineWords, string>? Line, int Marbles, TimeSpan Pause)
{
  public TimelineOperator? Operator { get; init; }

  /// <summary>The broken promise beside the points: what too few would have cost.</summary>
  public bool Broken { get; init; }

  public TimelineRing? Ring { get; init; }

  /// <summary>The phase the newest marble is in; null before the first one and once the hand has become a lap.</summary>
  public TimelinePhase? Phase => Ring is null && Marbles > 0 ? TimelineScript.Marbles[Marbles - 1].Phase : null;
}

/// <summary>
/// The game as marbles on a timeline (Components/FirstGame/GameTimeline): the first game's first hand, move by move, then the
/// ring it bends into. The short one is the recap inside the lesson; the long one goes on to a quick game's end and to 31. Pure.
/// </summary>
public static class TimelineScript
{
  /// <summary>Every marble of the hand in the order it comes out, each column's result last.</summary>
  public static IReadOnlyList<TimelineMarble> Marbles { get; } = Hand();

  public static IReadOnlyList<TimelineFrame> Short { get; } = Frames(whole: false);

  public static IReadOnlyList<TimelineFrame> Whole { get; } = Frames(whole: true);

  /// <summary>The cards of the trick in <paramref name="column"/>, in the order they were played.</summary>
  public static IReadOnlyList<Card> TrickAt(int column) => [.. Marbles.Where(m => m.Column == column).Select(m => m.Card).OfType<Card>()];

  /// <summary>Trump in the hand the marbles tell.</summary>
  public static Suit Trump { get; } = FirstGameHand.All[0].Trump;

  private static TimelineLane LaneOf(int seat) => seat switch
  {
    FirstGameHand.You => TimelineLane.You,
    FirstGameHand.Bix => TimelineLane.Bix,
    FirstGameHand.Ada => TimelineLane.Ada,
    _ => TimelineLane.Cleo,
  };

  private static List<TimelineMarble> Hand()
  {
    var hand = FirstGameHand.All[0];
    List<TimelineMarble> marbles = [.. hand.Bids.Select(b => new TimelineMarble(LaneOf(b.Seat), 0) { Text = "6" })];
    marbles.AddRange(hand.Bids.Select(b => new TimelineMarble(LaneOf(b.Seat), 1) { Text = b.Bid == Bid.Pass ? "–" : $"{(int)b.Bid}", Best = b.Seat == hand.Bidder }));
    marbles.Add(new(TimelineLane.Result, 1) { Text = $"{(int)hand.Bid}", Ours = true });
    marbles.Add(new(LaneOf(hand.Bidder), 2) { Suit = hand.Trump });
    foreach (var (trick, i) in hand.Tricks.Select((t, i) => (t, i)))
    {
      marbles.AddRange(trick.Cards.Select((card, place) =>
      {
        var seat = hand.SeatOf(trick.Leader, place);
        return new TimelineMarble(LaneOf(seat), 3 + i) { Card = card, First = place == 0, Best = seat == trick.Winner };
      }));
      marbles.Add(new(TimelineLane.Result, 3 + i) { Ours = new Seat(trick.Winner).Team == Team.NorthSouth });
    }
    marbles.Add(new(TimelineLane.Result, 9) { Text = $"+{hand.Points}", Ours = true });
    return marbles;
  }

  private static List<TimelineFrame> Frames(bool whole)
  {
    int Out(int column) => Marbles.Count(m => m.Column <= column);
    var glance = TimeSpan.FromMilliseconds(1000);
    List<TimelineFrame> frames =
    [
      new(whole ? w => w.OneHand : w => w.WatchItAgain, 0, glance),
      new(w => w.SixCards, Out(0), glance),
      new(w => w.Promises, Out(0) + 4, glance) { Operator = TimelineOperator.HighestPromise },
      new(w => w.AdaIsHighest, Out(1), glance) { Operator = TimelineOperator.HighestPromise },
      new(w => w.PicksTheBoss, Out(2), glance),
    ];
    Func<TimelineWords, string>?[] lines = whole
      ? [w => w.FourCards, null, w => w.SameSuit, w => w.BossBeatsAll, w => w.SixTimes, null]
      : [w => w.FourCards, w => w.SixTimes, null, null, null, null];
    frames.AddRange(lines.Select((line, i) => new TimelineFrame(line, Out(3 + i), glance) { Operator = TimelineOperator.BestCard }));
    frames.Add(new(w => w.FourPoints, Out(9), glance));
    if (!whole)
    {
      frames.Add(new(w => w.ThreeMore, Marbles.Count, glance) { Ring = new(1, 4, 0) });
      return frames;
    }

    var lap = TimeSpan.FromMilliseconds(1700);
    frames.Add(new(w => w.TooFew, Marbles.Count, glance) { Broken = true });
    frames.Add(new(w => w.AgainNewDealer, Marbles.Count, glance) { Ring = new(1, 4, 0) });
    frames.Add(new(w => w.QuickGame, Marbles.Count, lap) { Ring = new(2, 9, 0) });
    frames.Add(new(null, Marbles.Count, lap) { Ring = new(3, 9, -4) });
    frames.Add(new(null, Marbles.Count, lap + lap) { Ring = new(4, 21, -4, Won: true) });
    frames.Add(new(w => w.FullGame, Marbles.Count, glance) { Ring = new(4, 21, -4, Full: true) });
    frames.Add(new(null, Marbles.Count, lap) { Ring = new(5, 24, -4, Full: true) });
    frames.Add(new(null, Marbles.Count, lap) { Ring = new(6, 24, 1, Full: true) });
    frames.Add(new(null, Marbles.Count, lap) { Ring = new(7, 28, 1, Full: true) });
    frames.Add(new(w => w.ThirtyOne, Marbles.Count, glance) { Ring = new(8, 31, 1, Full: true, Won: true) });
    return frames;
  }
}
