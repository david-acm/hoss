using Hoss.Domain;
using Hoss.Ui.Text;
using static Hoss.Ui.FirstGame.FirstGameHand;

namespace Hoss.Ui.FirstGame;

/// <summary>What the learner is asked to tap: exactly one thing.</summary>
public enum FirstGameTap
{
  Card,
  Bid,
  Suit,
  Deal,

  /// <summary>The hand's score: on to the next hand, or the end.</summary>
  Score,

  /// <summary>The recap on the timeline is over (or skipped).</summary>
  Timeline,

  /// <summary>The last screen.</summary>
  End,
}

/// <summary>What a hand scored, on its card: "PROMISE KEPT!", "+4" and why.</summary>
public sealed record FirstGameScore(Func<FirstGameWords, string> Title, Func<FirstGameWords, string> Why, int Points, bool Ours);

/// <summary>
/// One step of the first game: the table's moment, the words, and either the one thing to tap (<see cref="Tap"/>) or how long it
/// stays before the next step comes by itself. A step that asks for a tap never moves on alone.
/// </summary>
/// <param name="Line">The words, or null when the ones on screen stay (the others are still playing their cards).</param>
public sealed record FirstGameStep(FirstGameMoment Moment, Func<FirstGameWords, string>? Line)
{
  public FirstGameTap? Tap { get; init; }

  public Card? Card { get; init; }

  public Bid? Bid { get; init; }

  public Suit? Suit { get; init; }

  /// <summary>The learner has made this kind of move before, so the glow comes a moment later: time to find it first.</summary>
  public bool Known { get; init; }

  /// <summary>The cards the words are about, raised and in full colour while the step shows (not for tapping).</summary>
  public IReadOnlyList<Card> Look { get; init; } = [];

  /// <summary>How long the table needs before the next step (cards flying, a trick gathered); the words may need longer.</summary>
  public TimeSpan Pause { get; init; }

  /// <summary>YOUR TEAM under Ada's name.</summary>
  public bool MeetAda { get; init; }

  /// <summary>Trump and Ada's promise are still a surprise: the table keeps them to itself.</summary>
  public bool HideTrump { get; init; }

  public bool HideBid { get; init; }

  public FirstGameScore? Score { get; init; }
}

/// <summary>
/// The first game, step by step: four fixed hands, one thing to tap at a time, a word for each thing right after it has been
/// seen. The order is the lesson: hand 1 plays cards, hand 2 makes a promise and picks trump, hand 3 breaks one, hand 4 goes Hoss.
/// Pure: the page (Pages/Learn) runs the clock.
/// </summary>
public static class FirstGameScript
{
  // Before Steps, which is written with them: statics are set in the order they stand here.
  private static readonly TimeSpan BetweenCards = TimeSpan.FromMilliseconds(650);
  private static readonly TimeSpan BetweenBids = TimeSpan.FromMilliseconds(900);
  private static readonly TimeSpan TrickGathered = TimeSpan.FromMilliseconds(3000);
  private static readonly TimeSpan DealLanded = TimeSpan.FromMilliseconds(2600);
  private static readonly TimeSpan BidsGathered = TimeSpan.FromMilliseconds(2300);

  /// <summary>The first screen's step is the first trick; the table opens on the second one.</summary>
  public static IReadOnlyList<FirstGameStep> Steps { get; } = Write();

  /// <summary>Where hand <paramref name="hand"/> (1 to 4) starts among the <see cref="Steps"/>.</summary>
  public static int StartOf(int hand) => Steps.TakeWhile(s => s.Moment.Hand < hand).Count();

  /// <summary>The first trick on the first screen: before the learner's card, and after the last one.</summary>
  public static FirstGameTrick FirstTrick => All[0].Tricks[0];

  /// <summary>How long a line stays when nobody has to tap: time to read it at an easy pace, never under two seconds.</summary>
  public static TimeSpan ReadingTime(string line) =>
    TimeSpan.FromMilliseconds(Math.Max(2000, 900 + 300 * line.Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries).Length));

  private static List<FirstGameStep> Write()
  {
    var s = new Writer();

    // Hand 1: only cards. Ada's promise and trump are already made, and stay a surprise.
    s.Hand(1, from: 1);
    s.Say(w => w.MeetAda, step => step with { MeetAda = true });
    s.Play("9C", w => w.YouStart, w => w.AdaWinsIt);
    s.Play("QS", w => w.GotASpade, w => w.BixIsHigher, opening: w => w.AdaStartsSpades);
    s.Play("9H", w => w.CanANineWin, w => w.HeartsAreBoss, opening: w => w.BixStartsSpades);
    s.Play("KD", w => w.TryYourKing, w => w.TheyHaveHearts);
    s.Play("KC", w => w.OneCardLeft, w => w.AdaSavesIt, opening: w => w.CleoStartsLast);
    s.Say(w => w.AdaPromised, step => step with { HideBid = false });
    s.Score(new(w => w.PromiseKept, w => w.AdaKept, 4, Ours: true));
    s.Ask(null, FirstGameTap.Timeline);

    // Hand 2: your own promise, and the boss suit you pick.
    s.Hand(2);
    s.Ask(w => w.YouDeal, FirstGameTap.Deal);
    s.Dealt(w => w.EveryonePromises);
    s.OthersBid();
    s.Say(w => w.CanYouDoBetter);
    s.Bid(w => w.SayThree, look: "AH AC KS");
    s.Say(w => w.HighestPromise, step => step with { Pause = BidsGathered });
    s.NameTrump(w => w.PickSpades, look: "JS KS 10S");
    s.Say(w => w.WinThree);
    s.Play("JS", w => w.CanAJackWin, w => w.JackOnTop);
    s.Play("AH", w => w.AceOfHearts, null);
    s.Play("9D", w => w.WeakNine, null);
    s.Play("10S", w => w.WhatBeatsAKing, w => w.ThatsThree);
    s.Play("KS", w => w.ExtraOnes, null);
    s.Play("AC", w => w.ExtraOnes, null);
    s.Score(new(w => w.PromiseKept, w => w.YouKept, 5, Ours: true));

    // Hand 3: their promise, and how to break it.
    s.Hand(3);
    s.Dealt(w => w.BixDeals);
    s.OthersBid();
    s.Bid(w => w.LetThemTry);
    s.OthersBid();
    s.TrumpNamed(w => w.WinThreeToBreak);
    s.Play("9C", w => w.PlayYourClub, null);
    s.Play("AD", w => w.StopTheKing, w => w.ThatsOne);
    s.Play("AS", w => w.YourBestCard, w => w.ThatsTwo);
    s.Play("10H", w => w.WillAdaHelp, w => w.AdasAce);
    s.Say(w => w.TheHandStops);
    s.Score(new(w => w.YouStoppedThem, w => w.TheyBroke, -4, Ours: false));

    // Hand 4: a Hoss, with cards that can't lose.
    s.Hand(4);
    s.Dealt(w => w.LastHand);
    s.OthersBid();
    s.Say(w => w.AllSix, step => step with { Look = All[3].Dealt[You] });
    s.Bid(w => w.TapHoss, look: "JH JD AH KH AS KS");
    s.OthersBid();
    s.NameTrump(w => w.PickHearts, look: "JH AH KH");
    s.Play("JH", w => w.WhoIsOnTop, null);
    s.Play("JD", w => w.RedJack, w => w.BothJacks);
    s.Play("AH", w => w.ToGo(4), null);
    s.Play("KH", w => w.ToGo(3), null);
    s.Play("AS", w => w.ToGo(2), null);
    s.Play("KS", w => w.ToGo(1), null);
    s.Score(new(w => w.HossMade, w => w.OnYourOwn, 12, Ours: true));
    s.Ask(null, FirstGameTap.End);
    return s.Steps;
  }

  /// <summary>Writes the steps in order, keeping count of the moves already on the table.</summary>
  private sealed class Writer
  {
    private FirstGameHand _hand = All[0];
    private int _moves;
    private int _trick;
    private readonly HashSet<FirstGameTap> _known = [];

    public List<FirstGameStep> Steps { get; } = [];

    private bool HideTrump => _hand.Number == 1 && _trick < 4;

    /// <summary>A new hand, not dealt yet; or, <paramref name="from"/> a trick, with the ones before it played.</summary>
    public void Hand(int number, int from = 0)
    {
      _hand = All[number - 1];
      _trick = from;
      _moves = from > 0 ? FirstGameTable.MovesTo(_hand, from) : 0;
    }

    private FirstGameStep At(Func<FirstGameWords, string>? line) =>
      new(new(_hand.Number, _moves), line) { HideTrump = HideTrump, HideBid = _hand.Number == 1 };

    public void Say(Func<FirstGameWords, string>? line, Func<FirstGameStep, FirstGameStep>? with = null) =>
      Steps.Add(with is null ? At(line) : with(At(line)));

    public void Ask(Func<FirstGameWords, string>? line, FirstGameTap tap, Func<FirstGameStep, FirstGameStep>? with = null)
    {
      var step = At(line) with { Tap = tap, Known = !_known.Add(tap) };
      Steps.Add(with is null ? step : with(step));
    }

    public void Score(FirstGameScore score) => Ask(null, FirstGameTap.Score, step => step with { Score = score, HideBid = false, HideTrump = false });

    public void Dealt(Func<FirstGameWords, string> line)
    {
      _moves = 1;
      Say(line, step => step with { Pause = DealLanded });
    }

    /// <summary>The others' bids, up to the learner's own or to the end of the bidding. The words on screen stay.</summary>
    public void OthersBid()
    {
      if (Steps[^1].Tap == FirstGameTap.Bid)
        Steps.Add(At(null) with { Pause = BetweenBids });   // the learner's own lands first
      while (_moves - 1 < _hand.Bids.Count && _hand.Bids[_moves - 1].Seat != You)
      {
        _moves++;
        // The last bid stays until all of them are gathered to the winner.
        Steps.Add(At(null) with { Pause = _moves - 1 < _hand.Bids.Count ? BetweenBids : BidsGathered });
      }
    }

    public void Bid(Func<FirstGameWords, string> line, string? look = null)
    {
      Ask(line, FirstGameTap.Bid, step => step with { Bid = _hand.Bids[_moves - 1].Bid, Look = Cards(look) });
      _moves++;
    }

    public void NameTrump(Func<FirstGameWords, string> line, string look)
    {
      Ask(line, FirstGameTap.Suit, step => step with { Suit = _hand.Trump, Look = Cards(look) });
      _moves++;
    }

    public void TrumpNamed(Func<FirstGameWords, string> line)
    {
      _moves++;
      Say(line, step => step with { Pause = BidsGathered });
    }

    /// <summary>
    /// A trick: the cards before the learner's (under <paramref name="opening"/>), the tap, the cards after it, and what came of
    /// it (<paramref name="result"/>; without one the asking words stay).
    /// </summary>
    public void Play(string card, Func<FirstGameWords, string> ask, Func<FirstGameWords, string>? result, Func<FirstGameWords, string>? opening = null)
    {
      var trick = _hand.Tricks[_trick];
      var mine = Enumerable.Range(0, trick.Cards.Count).First(i => _hand.SeatOf(trick.Leader, i) == You);
      for (var i = 0; i < mine; i++)
      {
        _moves++;
        Steps.Add(At(opening ?? ask) with { Pause = BetweenCards });
      }
      Ask(ask, FirstGameTap.Card, step => step with { Card = Card.Parse(card) });
      _moves++;
      for (var i = mine + 1; i < trick.Cards.Count; i++)
      {
        Steps.Add(At(null) with { Pause = BetweenCards });
        _moves++;
      }
      _trick++;
      if (result is null)
      {
        Steps.Add(At(null) with { Pause = TrickGathered });
        return;
      }
      // The last card lands before the words say what came of it.
      Steps.Add(At(null) with { Pause = BetweenCards });
      Steps.Add(At(result) with { Pause = TrickGathered - BetweenCards });
    }

    private static IReadOnlyList<Card> Cards(string? cards) => cards is null ? [] : [.. cards.Split(' ').Select(Card.Parse)];
  }
}
