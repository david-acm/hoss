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
/// One moment of the timeline: how many marbles are out, and the words. Words wait for the viewer's NEXT (the recap's play on by themselves); a frame without its own
/// follows by itself after the last one's <paramref name="Pause"/>, under the words on screen.
/// </summary>
public sealed record TimelineFrame(Func<TimelineWords, string>? Line, int Marbles, TimeSpan Pause)
{
  public TimelineOperator? Operator { get; init; }

  /// <summary>The broken promise beside the points: what too few would have cost.</summary>
  public bool Broken { get; init; }

  public TimelineRing? Ring { get; init; }
}

/// <summary>One timeline to play: the marbles of a hand in the order they come out, each column's result last, and its moments.</summary>
/// <param name="Trump">Trump in the hand the marbles tell.</param>
public sealed record TimelineReel(IReadOnlyList<TimelineMarble> Marbles, IReadOnlyList<TimelineFrame> Frames, Suit Trump)
{
  /// <summary>The cards of the trick in <paramref name="column"/>, in the order they were played.</summary>
  public IReadOnlyList<Card> TrickAt(int column) => [.. Marbles.Where(m => m.Column == column).Select(m => m.Card).OfType<Card>()];

  /// <summary>The phase the newest marble is in; null before the first one and once the hand has become a lap.</summary>
  public TimelinePhase? PhaseOf(TimelineFrame frame) => frame.Ring is null && frame.Marbles > 0 ? Marbles[frame.Marbles - 1].Phase : null;
}

/// <summary>
/// The game as marbles on a timeline (Components/FirstGame/GameTimeline). The short one is the recap inside the lesson: its
/// second hand, the learner's own promise, played by itself in about ten seconds. The long one tells the first hand move by
/// move, then the ring it bends into, a quick game's end and the way to 31. Pure.
/// </summary>
public static class TimelineScript
{
  public static TimelineReel Short { get; } = Of(FirstGameHand.All[1], Replay);

  public static TimelineReel Whole { get; } = Of(FirstGameHand.All[0], Tour);

  private static TimelineReel Of(FirstGameHand hand, Func<IReadOnlyList<TimelineMarble>, IReadOnlyList<TimelineFrame>> frames)
  {
    var marbles = MarblesOf(hand);
    return new(marbles, frames(marbles), hand.Trump);
  }

  private static int Out(IReadOnlyList<TimelineMarble> marbles, int column) => marbles.Count(m => m.Column <= column);

  private static TimelineLane LaneOf(int seat) => seat switch
  {
    FirstGameHand.You => TimelineLane.You,
    FirstGameHand.Bix => TimelineLane.Bix,
    FirstGameHand.Ada => TimelineLane.Ada,
    _ => TimelineLane.Cleo,
  };

  private static List<TimelineMarble> MarblesOf(FirstGameHand hand)
  {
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

  /// <summary>The recap: no words of its own on the way, so that it plays through and only its end waits.</summary>
  private static List<TimelineFrame> Replay(IReadOnlyList<TimelineMarble> marbles)
  {
    TimelineFrame Shown(int column, int milliseconds, TimelineOperator? by = null) =>
      new(null, Out(marbles, column), TimeSpan.FromMilliseconds(milliseconds)) { Operator = by };
    return
    [
      new(w => w.WatchItAgain, 0, TimeSpan.FromMilliseconds(1000)),
      Shown(0, 1100),
      Shown(1, 1700, TimelineOperator.HighestPromise),
      Shown(2, 1000),
      .. Enumerable.Range(3, 6).Select(column => Shown(column, 800, TimelineOperator.BestCard)),
      new(w => w.AskWhy, marbles.Count, TimeSpan.FromMilliseconds(1000)),
    ];
  }

  private static List<TimelineFrame> Tour(IReadOnlyList<TimelineMarble> marbles)
  {
    var glance = TimeSpan.FromMilliseconds(1000);
    var lap = TimeSpan.FromMilliseconds(1700);
    Func<TimelineWords, string>?[] tricks = [w => w.FourCards, null, w => w.SameSuit, w => w.BossBeatsAll, w => w.SixTimes, null];
    return
    [
      new(w => w.OneHand, 0, glance),
      new(w => w.SixCards, Out(marbles, 0), glance),
      new(w => w.Promises, Out(marbles, 0) + 4, glance) { Operator = TimelineOperator.HighestPromise },
      new(w => w.AdaIsHighest, Out(marbles, 1), glance) { Operator = TimelineOperator.HighestPromise },
      new(w => w.PicksTheBoss, Out(marbles, 2), glance),
      .. tricks.Select((line, i) => new TimelineFrame(line, Out(marbles, 3 + i), glance) { Operator = TimelineOperator.BestCard }),
      new(w => w.FourPoints, marbles.Count, glance),
      new(w => w.TooFew, marbles.Count, glance) { Broken = true },
      new(w => w.AgainNewDealer, marbles.Count, glance) { Ring = new(1, 4, 0) },
      new(w => w.QuickGame, marbles.Count, lap) { Ring = new(2, 9, 0) },
      new(null, marbles.Count, lap) { Ring = new(3, 9, -4) },
      new(null, marbles.Count, lap + lap) { Ring = new(4, 21, -4, Won: true) },
      new(w => w.FullGame, marbles.Count, glance) { Ring = new(4, 21, -4, Full: true) },
      new(null, marbles.Count, lap) { Ring = new(5, 24, -4, Full: true) },
      new(null, marbles.Count, lap) { Ring = new(6, 24, 1, Full: true) },
      new(null, marbles.Count, lap) { Ring = new(7, 28, 1, Full: true) },
      new(w => w.ThirtyOne, marbles.Count, glance) { Ring = new(8, 31, 1, Full: true, Won: true) },
    ];
  }
}
