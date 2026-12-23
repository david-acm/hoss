using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Theme;

namespace Hoss.Ui.Table;

/// <summary>
/// The table's sounds, synthesized in hoss-feedback.js (no audio files), one set per theme: the wooden table's wood,
/// brass and plucked strings, neon's chiptune. The names stay the same in both; only the instrument changes.
/// </summary>
public enum Sound
{
  /// <summary>A soft flick as one of your dealt cards lands.</summary>
  Deal,

  /// <summary>A card landing on the felt.</summary>
  Card,

  /// <summary>A soft sweep as a taken trick is gathered to its winner.</summary>
  Collect,

  /// <summary>A bid placed: a wooden tok on wood, a blip that jumps the octave on neon.</summary>
  Bid,

  /// <summary>The score lands: a brass counter bell on wood, a coin on neon.</summary>
  Count,

  /// <summary>The one success sound: your team took it (a trick worth a shout, a hand, the game).</summary>
  Success,

  /// <summary>The one fail sound: a set, a lost hand or game.</summary>
  Fail,

  /// <summary>Your move: a double knock on the tabletop on wood, two notes sliding up on neon.</summary>
  Turn,

  /// <summary>A Hoss called: the bid's sound four times, quickening.</summary>
  Hoss,

  /// <summary>A big win: the success motif and one note further (C5 G5 C6).</summary>
  SuccessBig,

  /// <summary>A big loss: the fail motif and one note lower (G4 E♭4 C4).</summary>
  FailBig,

  /// <summary>The game won: four notes up (C5 E5 G5 C6).</summary>
  Fanfare,

  /// <summary>The game lost: a slow fall (G4 E♭4 C4).</summary>
  Fall,

  /// <summary>The right bar slammed on the felt: a card landing, much heavier.</summary>
  Slam,

  /// <summary>A heartbeat, lub-dub: hoss-feedback.js beats it with the moods (issue 372), never a cue of its own.</summary>
  Heartbeat,

  /// <summary>A hand on the line went against your team: a sad wah-wah, four falling notes, in place of the loss's sound (issue 372).</summary>
  Wahwah,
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

  /// <summary>Your team won the game: the longest rising pattern.</summary>
  Win,

  /// <summary>Your team lost the game: a long falling pattern.</summary>
  Loss,

  /// <summary>Your move has waited 15 s: a tick-tock (the idle reminder's first, the lightest).</summary>
  Nudge,

  /// <summary>Your team took a trick: a light tap, then a firmer one.</summary>
  TrickWon,

  /// <summary>They took a trick that hurts: one soft buzz.</summary>
  TrickLost,

  /// <summary>A Hoss called: taps that quicken.</summary>
  Hoss,

  /// <summary>A Double Hoss: the Hoss roll and two more taps.</summary>
  DoubleHoss,

  /// <summary>Your team made its bid, or set theirs: three rising taps.</summary>
  HandWon,

  /// <summary>Your team was set: falling.</summary>
  HandLost,

  /// <summary>A big win (a Hoss made or set, the lead swinging your way): rising, ending long.</summary>
  BigWon,

  /// <summary>A big loss: long, then shorter.</summary>
  BigLost,

  /// <summary>The right bar slammed on the felt: a heavy thud and its echo.</summary>
  Slam,

  /// <summary>Your move has waited 30 s: three firmer knocks (the idle reminder's second).</summary>
  NudgeAgain,

  /// <summary>Your move has waited 60 s: two thuds and a long buzz (the idle reminder's last, the strongest).</summary>
  NudgeLast,

  /// <summary>A heartbeat, lub-dub, in step with its sound: hoss-feedback.js beats it with the moods (issue 372).</summary>
  Heartbeat,

  /// <summary>The card that decided the hand lands: a heavy hit in place of its tap (issue 372).</summary>
  Decisive,

  /// <summary>A hand on the line went against your team: a buzz with each note of the wah-wah, the last long (issue 372).</summary>
  Wahwah,

  /// <summary>A hand on the line went your team's way: three buzzes with the celebration (issue 372).</summary>
  Triumph,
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

/// <summary>
/// What one change of the table sounds and feels like; <see cref="CollectEnds"/> is when a trick it took is gone, and
/// <see cref="Shifts"/> how the music's mood changes with it (issue 372).
/// </summary>
public sealed record TableCue(IReadOnlyList<Tone> Tones, IReadOnlyList<Buzz> Buzzes, TimeSpan? CollectEnds = null)
{
  public static TableCue None { get; } = new([], []);

  /// <summary>The music's mood shifts of the change, in time order (none for most changes).</summary>
  public IReadOnlyList<Shift> Shifts { get; init; } = [];

  public bool IsEmpty => Tones.Count == 0 && Buzzes.Count == 0 && Shifts.Count == 0;

  /// <summary>This cue and <paramref name="other"/> as one, from the same moment: taps too close together merge.</summary>
  public TableCue With(TableCue other) =>
    new([.. Tones, .. other.Tones], TableCues.Merge([.. Buzzes, .. other.Buzzes]), CollectEnds ?? other.CollectEnds)
    {
      Shifts = [.. Shifts, .. other.Shifts],
    };
}

/// <summary>The theme's timings the cues follow: the same tokens the card motion and the deal animate with.</summary>
public sealed record CueTiming(CardMotion Cards, TimeSpan DealStep, TimeSpan DealFlight, TimeSpan Count)
{
  public static CueTiming For(HossTheme theme) =>
    new(CardMotion.For(theme.Palette), CardMotion.Ms(theme.Motion.DealStep), CardMotion.Ms(theme.Motion.Deal), CardMotion.Ms(theme.Motion.Count));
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

  /// <summary>How long the wah-wah plays before the music opens up again (hoss-feedback.js's span for it).</summary>
  public static readonly TimeSpan WahwahLength = TimeSpan.FromMilliseconds(2000);

  /// <summary>
  /// How long after the deciding card's hit a loss's wah-wah starts: just past the hit's aftershocks, so the heartbeat, the
  /// hit and the wah-wah follow one another (the owner's asks, 2026-12-23: less delay after the heartbeat, a wah-wah in
  /// place of the flatline).
  /// </summary>
  public static readonly TimeSpan WahwahAfter = TimeSpan.FromMilliseconds(350);

  /// <summary>Your move's sound and pattern come this long after the moment they follow.</summary>
  public static readonly TimeSpan TurnGap = TimeSpan.FromMilliseconds(250);

  /// <summary>
  /// Your dealt cards landing one by one (Hand: card i is the deal's (i * 4 + order)th, one deal step apart), timed from
  /// the deal starting on screen: with a new hand, or when the pairing reveal releases the deal it held back (issue 444).
  /// </summary>
  public static TableCue Deal(TableView view, CueTiming timing)
  {
    if (!view.Seated)
      return TableCue.None;
    var order = TableMotion.DealStep(view, view.MySeat, 0);
    var at = Enumerable.Range(0, view.Hand.Count).Select(i => timing.DealStep * ((double)i * Seat.Count + order) + timing.DealFlight).ToList();
    return new([.. at.Select(t => new Tone(Sound.Deal, t))], Merge(at.Select(t => new Buzz(Pattern.Deal, t))));
  }

  /// <summary>
  /// The deal the pairing reveal held back, as it is released (issue 444): its cards' taps, then your move's, the way
  /// <see cref="For"/> plays a deal seen live, since nothing was played while the reveal was up.
  /// </summary>
  public static TableCue ReleasedDeal(TableView view, CueTiming timing)
  {
    var deal = Deal(view, timing);
    if (!view.IsMyMove)
      return deal;
    var at = deal.Tones.Count == 0 ? TimeSpan.Zero : deal.Tones.Max(t => t.At) + TurnGap;
    return new([.. deal.Tones, new(Sound.Turn, at)], Merge([.. deal.Buzzes, new(Pattern.Turn, at)]));
  }

  /// <summary>
  /// The cue for <paramref name="after"/> replacing <paramref name="before"/> on screen (null: the page just opened,
  /// so nothing plays). <paramref name="leadWait"/> is how long a new lead still waits for a trick being collected
  /// (TrickArea's wait). Times count from the change being on screen, on the same tokens the motion uses.
  /// </summary>
  public static TableCue For(TableView? before, TableView after, CueTiming timing, TimeSpan leadWait = default)
  {
    if (before is null || ReferenceEquals(before.Game, after.Game) || before.Game.GameId != after.Game.GameId || before.MySeat != after.MySeat)
      return TableCue.None;

    var (cue, lastCard) = Moment(before, after, timing, leadWait);
    return Thrilled(before, after, cue, lastCard, timing);
  }

  /// <summary>
  /// The thrilling moments of a change (issue 372): the table's mood shifts when its <see cref="Thrill.MoodOf"/> changes
  /// (to the brink as the last trick on the line is laid bare, else at once; hoss-feedback.js muffles the music and beats
  /// the heartbeat with it). The card that decides a thrilling hand lands with a heavy hit in place of its tap and hushes
  /// the heart; as the summary would open the result comes: three buzzes for your team's win (the celebration is
  /// <see cref="Celebrations"/>'); its loss plays a sad wah-wah just after the hit (<see cref="WahwahAfter"/>) with one long
  /// buzz, in place of the hand's own buzz and loss sound, and the music opens up once it has died away. A spectator gets the shifts and the plain taps and sounds.
  /// </summary>
  private static TableCue Thrilled(TableView before, TableView after, TableCue cue, TimeSpan? lastCard, CueTiming timing)
  {
    var from = Thrill.MoodOf(before);
    var to = Thrill.MoodOf(after);
    if (from == to)
      return cue;

    if (to == Mood.Brink)
      return cue with { Shifts = [new(to, cue.CollectEnds ?? TimeSpan.Zero)] };
    if (lastCard is not { } landed)
      return cue with { Shifts = [new(to, TimeSpan.Zero)] };
    if (!Thrill.Decides(before))
      return cue with { Shifts = [new(to, landed)] };

    var opens = SummaryOpens(before, after, timing);
    if (!after.Seated || Impact.For(before, after) is not { } impact)
      return cue with { Shifts = [new(Mood.Hush, landed), new(to, opens)] };

    var won = impact.Side == Side.Good;
    var tones = cue.Tones.ToList();
    var buzzes = cue.Buzzes.Where(b => b.Pattern != Pattern.TrickWon && !(b.At == opens && b.Pattern == PatternOf(impact))).ToList();
    if (buzzes.FindLastIndex(b => b.At == landed && b.Pattern is Pattern.Card or Pattern.Slam) is var i and >= 0)
      buzzes[i] = new(Pattern.Decisive, landed);
    var wah = landed + WahwahAfter;
    buzzes.Add(won ? new(Pattern.Triumph, opens) : new(Pattern.Wahwah, wah));
    if (!won)
    {
      tones.RemoveAll(t => t.At == opens && t.Sound is Sound.Fail or Sound.FailBig);
      tones.Add(new(Sound.Wahwah, wah));
    }

    return cue with
    {
      Tones = [.. tones.OrderBy(t => t.At)],
      Buzzes = Merge(buzzes),
      Shifts = [new(Mood.Hush, landed), new(to, won ? opens : wah + WahwahLength)],
    };
  }

  /// <summary>When the summary opens after the change that scored a hand: once its last trick has gone, if it was on the felt.</summary>
  private static TimeSpan SummaryOpens(TableView before, TableView after, CueTiming timing) =>
    before.Stage == GameStage.Playing && after.Game.LastTrick is not null ? timing.Cards.LastTakenTrick : TimeSpan.Zero;

  /// <summary>The sounds and vibrations of a change, and when the hand's last card landed if it did (null otherwise).</summary>
  private static (TableCue Cue, TimeSpan? LastCard) Moment(TableView before, TableView after, CueTiming timing, TimeSpan leadWait)
  {

    var tones = new List<Tone>();
    var buzzes = new List<Buzz>();
    TimeSpan? collectEnds = null;
    var sameHand = before.Game.HandNumber == after.Game.HandNumber;
    var gameOver = after.Stage == GameStage.Finished && before.Stage != GameStage.Finished;
    var scored = after.Game.LastHand is { } hand && hand.HandNumber != before.Game.LastHand?.HandNumber;

    var impact = Impact.For(before, after);
    var trump = after.TrumpShown;

    if (gameOver)
    {
      // The game ended in front of the player (issue 467): its last cards land and the trick goes to its winner, held a
      // second longer, before the game-won screen takes the table's place (Game.razor). Then the outcome and its pattern.
      // A spectator hears the plain outcome and feels nothing (the ladder is your team's).
      var opens = TimeSpan.Zero;
      if (before.Stage == GameStage.Playing && after.Game.LastTrick is not null)
      {
        Land(TakenFresh(before, after), trump, TimeSpan.Zero, timing, tones, buzzes);
        opens = timing.Cards.LastTakenTrick;
      }
      var won = after.Game.Winner == after.Us;
      if (impact is { Tier: Tier.Game } game)
      {
        tones.Add(new(won ? Sound.Fanfare : Sound.Fall, opens));
        buzzes.Add(new(PatternOf(game), opens));
      }
      else
        tones.Add(new(won ? Sound.Success : Sound.Fail, opens));
      return (new(tones, Merge(buzzes)), null);
    }

    if (scored)
    {
      // The hand's last cards land, then the summary opens once the trick has gone (Game.razor), with the shout.
      TimeSpan? lastCard = null;
      if (sameHand)
      {
        var taps = buzzes.Count;
        var landed = Land(TakenFresh(before, after), trump, TimeSpan.Zero, timing, tones, buzzes);
        if (buzzes.Count > taps)
          lastCard = landed;
        // Every trick your team takes buzzes, the hand's last one too, as it is gathered (held a second longer than the
        // others, CardMotion.LastTrickLinger); the hand's own verdict follows as the summary opens.
        if (Impact.OfTrick(before, after) is { Side: Side.Good })
          buzzes.Add(new(Pattern.TrickWon, landed + timing.Cards.Hold + CardMotion.LastTrickLinger));
      }
      var opens = SummaryOpens(before, after, timing);
      if (impact is { Tier: Tier.Big } big)
        tones.Add(new(big.Side == Side.Good ? Sound.SuccessBig : Sound.FailBig, opens));
      else if (Outcome(before, after) is { } outcome)
        tones.Add(new(outcome, opens));
      tones.Add(new(Sound.Count, opens + timing.Count));
      if (impact is not null)
        buzzes.Add(new(PatternOf(impact), opens));
      return (new(tones, Merge(buzzes)), lastCard);
    }

    if (!sameHand && after.Stage == GameStage.Bidding && after.Seated)
    {
      var deal = Deal(after, timing);
      tones.AddRange(deal.Tones);
      buzzes.AddRange(deal.Buzzes);
    }
    else if (sameHand && TrickTaken(before, after))
    {
      // TrickArea: the taken trick's unseen cards land a stagger apart, it is held, then gathered to the winner.
      var landed = Land(TakenFresh(before, after), trump, TimeSpan.Zero, timing, tones, buzzes);
      var gathered = landed + timing.Cards.Hold;
      tones.Add(new(Outcome(before, after) ?? Sound.Collect, gathered));
      if (impact is { Tier: Tier.Trick } trick)
        buzzes.Add(new(PatternOf(trick), gathered));
      collectEnds = gathered + timing.Cards.Collect;
      // A lead already made waits until the trick is on its way out.
      Land(Plays(after.Game.CurrentTrick).Select(p => p.Card), trump, gathered + timing.Cards.Collect / 2, timing, tones, buzzes);
    }
    else if (sameHand && Plays(after.Game.CurrentTrick).Count > Plays(before.Game.CurrentTrick).Count)
    {
      var shown = Plays(before.Game.CurrentTrick).Select(p => p.Card).ToHashSet();
      Land(Plays(after.Game.CurrentTrick).Select(p => p.Card).Where(c => !shown.Contains(c)), trump, leadWait, timing, tones, buzzes);
    }
    else if (sameHand && after.Game.Bids.Count > before.Game.Bids.Count)
    {
      if (impact is { Tier: Tier.Hoss or Tier.DoubleHoss } hoss)
      {
        tones.Add(new(Sound.Hoss, TimeSpan.Zero));
        buzzes.Add(new(PatternOf(hoss), TimeSpan.Zero));
      }
      else
        tones.Add(new(Sound.Bid, TimeSpan.Zero));
    }

    if (!before.IsMyMove && after.IsMyMove)
    {
      var at = tones.Count == 0 ? TimeSpan.Zero : tones.Max(t => t.At) + TurnGap;
      tones.Add(new(Sound.Turn, at));
      buzzes.Add(new(Pattern.Turn, at));
    }

    return (new(tones, Merge(buzzes), collectEnds), null);
  }

  /// <summary>How a reaction sounds for a viewer on team <paramref name="us"/>: a won trick only cheers, a lost one is only swept.</summary>
  public static Outcome OutcomeOf(Reaction reaction, Team us)
  {
    var ours = reaction.Seat is { } seat && new Seat(seat).Team == us;
    return reaction.Kind switch
    {
      ReactionKind.TrickWon => ours ? Table.Outcome.Success : Table.Outcome.None,
      ReactionKind.TrickLost => ours ? Table.Outcome.None : Table.Outcome.Success,
      ReactionKind.Trumped or ReactionKind.HandMade => ours ? Table.Outcome.Success : Table.Outcome.Fail,
      ReactionKind.TrumpedVictim => ours ? Table.Outcome.Fail : Table.Outcome.Success,
      // Centre bursts are said from the viewer's side: a cheer is ours, a groan or a "wow" at the others is theirs.
      ReactionKind.Set or ReactionKind.CleanSweep or ReactionKind.BigSwing =>
        reaction.Mood == ReactionMood.Cheer ? Table.Outcome.Success : Table.Outcome.Fail,
      ReactionKind.GameWon => Table.Outcome.Success,
      ReactionKind.GameLost => Table.Outcome.Fail,
      ReactionKind.HossCalled or ReactionKind.DoubleHoss or ReactionKind.StuckDealer => Table.Outcome.None,
      ReactionKind.Quick => Table.Outcome.None,   // what a person chose to say: a bubble, never a sound
      ReactionKind.Void => Table.Outcome.None,    // the card landing already taps; the trick's outcome has its own sound
      _ => throw new ArgumentOutOfRangeException(nameof(reaction), reaction.Kind, "Every shout needs a sound (or none)."),
    };
  }

  /// <summary>Buzzes in time order, none closer than <see cref="MinTapGap"/> to the one kept before it; any pattern beats a tap (your move, a rung of the ladder).</summary>
  public static IReadOnlyList<Buzz> Merge(IEnumerable<Buzz> buzzes)
  {
    var kept = new List<Buzz>();
    foreach (var buzz in buzzes.OrderBy(b => b.At))
    {
      if (kept.Count > 0 && buzz.At - kept[^1].At < MinTapGap)
      {
        if (IsTap(kept[^1].Pattern) && !IsTap(buzz.Pattern))
          kept[^1] = kept[^1] with { Pattern = buzz.Pattern };
        continue;
      }

      kept.Add(buzz);
    }

    return kept;
  }

  private static bool IsTap(Pattern pattern) => pattern is Pattern.Deal or Pattern.Card;

  /// <summary>The ladder's pattern for a moment: wins rise, losses fall, a bigger tier is longer.</summary>
  public static Pattern PatternOf(Impact impact) => (impact.Tier, impact.Side) switch
  {
    (Tier.Trick, Side.Good) => Pattern.TrickWon,
    (Tier.Trick, Side.Bad) => Pattern.TrickLost,
    (Tier.Hoss, _) => Pattern.Hoss,
    (Tier.DoubleHoss, _) => Pattern.DoubleHoss,
    (Tier.Hand, Side.Good) => Pattern.HandWon,
    (Tier.Hand, Side.Bad) => Pattern.HandLost,
    (Tier.Big, Side.Good) => Pattern.BigWon,
    (Tier.Big, Side.Bad) => Pattern.BigLost,
    (Tier.Game, Side.Good) => Pattern.Win,
    _ => Pattern.Loss,
  };

  /// <summary>The biggest shout of the change that has a sound.</summary>
  private static Sound? Outcome(TableView before, TableView after) =>
    Reactions.Detect(before, after).OrderByDescending(r => r.Priority).Select(r => OutcomeOf(r, after.Us))
      .FirstOrDefault(o => o != Table.Outcome.None) switch
    {
      Table.Outcome.Success => Sound.Success,
      Table.Outcome.Fail => Sound.Fail,
      _ => null,
    };

  /// <summary>
  /// <paramref name="cards"/> landing in order a stagger apart from <paramref name="wait"/> (TrickArea's order); the right
  /// bar slams down instead of landing (<see cref="CardMotion.Slams"/>). Returns when the last lands.
  /// </summary>
  private static TimeSpan Land(IEnumerable<Card> cards, Suit? trump, TimeSpan wait, CueTiming timing, List<Tone> tones, List<Buzz> buzzes)
  {
    var landed = TimeSpan.Zero;
    foreach (var (card, i) in cards.Select((c, i) => (c, i)))
    {
      landed = wait + timing.Cards.Stagger * i + timing.Cards.Play;
      var slam = CardMotion.Slams(card, trump);
      tones.Add(new(slam ? Sound.Slam : Sound.Card, landed));
      buzzes.Add(new(slam ? Pattern.Slam : Pattern.Card, landed));
    }

    return landed;
  }

  private static IReadOnlyList<PlayView> Plays(TrickView? trick) => trick?.Plays ?? [];

  /// <summary>The cards of the trick just taken that were not on the felt yet.</summary>
  private static IEnumerable<Card> TakenFresh(TableView before, TableView after)
  {
    if (!TrickTaken(before, after))
      return [];
    var shown = Plays(before.Game.CurrentTrick).Select(p => p.Card).ToHashSet();
    return after.Game.LastTrick!.Plays.Select(p => p.Card).Where(c => !shown.Contains(c)).ToList();
  }

  private static bool TrickTaken(TableView before, TableView after) =>
    after.Game.LastTrick is { WonBy: not null, Plays.Count: > 0 } now
    && !(before.Game.HandNumber == after.Game.HandNumber && before.Game.LastTrick is { } was
         && was.Leader == now.Leader && was.WonBy == now.WonBy && was.Plays.SequenceEqual(now.Plays));
}
