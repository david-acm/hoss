using Hoss.Domain;
using Hoss.Ui.Table;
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

  /// <summary>NEXT, under words that ask for nothing else: the learner goes on when they have read them.</summary>
  Next,

  /// <summary>The hand's score: on to the next hand, or the end.</summary>
  Score,

  /// <summary>TAKE IT BACK: the weaker of two cards comes back to the hand, and nothing is lost.</summary>
  TakeBack,

  /// <summary>The recap on the timeline is over (or skipped).</summary>
  Timeline,

  /// <summary>The last screen.</summary>
  End,
}

/// <summary>Something on the table that the words can be about.</summary>
public enum FirstGameSpot
{
  /// <summary>A card, on the felt or in the learner's hand.</summary>
  Card,
  Seat,

  /// <summary>A seat's bid on the felt.</summary>
  Bid,

  /// <summary>One trick on the score bar, counted from our end.</summary>
  Trick,

  /// <summary>Our tricks on the score bar, as many as said.</summary>
  Tricks,

  /// <summary>The promise's flag on the score bar.</summary>
  Flag,

  /// <summary>The trump suit's mark on the felt.</summary>
  Trump,

  /// <summary>The learner's cards, all of them.</summary>
  Hand,

  /// <summary>A card of the boss suit's row, high to low (<see cref="FirstGameStep.Ladder"/>).</summary>
  Rung,

  /// <summary>That whole row.</summary>
  Rungs,
}

/// <summary>One thing the words are about: it glows, and a finger points at the first of them.</summary>
/// <param name="At">The seat, or the number of the trick or the rung.</param>
public readonly record struct FirstGameLook(FirstGameSpot Spot, int At = 0, Card? Card = null)
{
  public static IReadOnlyList<FirstGameLook> Cards(string cards) => [.. cards.Split(' ').Select(c => new FirstGameLook(FirstGameSpot.Card, Card: Domain.Card.Parse(c)))];
}

/// <summary>What a hand scored, on its card: "PROMISE KEPT!", "+4" and why.</summary>
public sealed record FirstGameScore(Func<FirstGameWords, string> Title, Func<FirstGameWords, string> Why, int Points, bool Ours)
{
  /// <summary>The one thing to remember from the hand.</summary>
  public required Func<FirstGameWords, string> Recap { get; init; }
}

/// <summary>One of the things a learner may tap where the lesson lets them choose. None of them is wrong.</summary>
/// <param name="Aside">What the lesson says and shows for this answer, before it goes on with the hand as written.</param>
public sealed record FirstGameChoice(IReadOnlyList<FirstGameStep> Aside)
{
  public Card? Card { get; init; }

  public Bid? Bid { get; init; }
}

/// <summary>
/// One step of the first game: the table's moment, the words, and either the thing to tap (<see cref="Tap"/>: one, or one of
/// the <see cref="Choices"/>) or, while the
/// others play, how long it stays before the next step comes by itself. Words never move on alone.
/// </summary>
/// <param name="Line">The words (their marks: <see cref="LessonText"/>), or null when the ones on screen stay.</param>
public sealed record FirstGameStep(FirstGameMoment Moment, Func<FirstGameWords, string>? Line)
{
  /// <summary>What the hand is about, over the felt while its cards are dealt; it asks for no tap.</summary>
  public Func<FirstGameWords, string>? Title { get; init; }

  public FirstGameTap? Tap { get; init; }

  public Card? Card { get; init; }

  public Bid? Bid { get; init; }

  public Suit? Suit { get; init; }

  /// <summary>The learner picks: each of these glows, and no finger says which.</summary>
  public IReadOnlyList<FirstGameChoice> Choices { get; init; } = [];

  /// <summary>The learner has made this kind of move before, so the glow comes a moment later: time to find it first.</summary>
  public bool Known { get; init; }

  /// <summary>What the words are about, beside the thing to tap.</summary>
  public IReadOnlyList<FirstGameLook> Look { get; init; } = [];

  /// <summary>How long the table needs before the next step (cards flying, a trick gathered); only without a tap.</summary>
  public TimeSpan Pause { get; init; }

  /// <summary>YOUR TEAM under Ada's name.</summary>
  public bool MeetAda { get; init; }

  /// <summary>Trump and Ada's promise are still a surprise: the table keeps them to itself.</summary>
  public bool HideTrump { get; init; }

  public bool HideBid { get; init; }

  /// <summary>Cards in a row over the felt, high to low: one plain suit, or the boss suit with both jacks on top.</summary>
  public CoachLadder? Ladder { get; init; }

  public FirstGameScore? Score { get; init; }
}

/// <summary>
/// The first game, step by step: four fixed hands, one tap at a time (three times the learner chooses which), a word for each thing right after it has been
/// seen. The order is the lesson: hand 1 plays cards, hand 2 makes a promise and picks trump, hand 3 breaks one, hand 4 goes Hoss.
/// Pure: the page (Pages/Learn) runs the clock.
/// </summary>
public static class FirstGameScript
{
  // Before Steps, which is written with them: statics are set in the order they stand here.
  private static readonly TimeSpan BetweenCards = TimeSpan.FromMilliseconds(650);
  private static readonly TimeSpan BetweenBids = TimeSpan.FromMilliseconds(900);
  private static readonly TimeSpan TrickSeen = TimeSpan.FromMilliseconds(1500);
  private static readonly TimeSpan TrickGathered = TimeSpan.FromMilliseconds(900);
  private static readonly TimeSpan DealLanded = TimeSpan.FromMilliseconds(2200);
  private static readonly TimeSpan BidsGathered = TimeSpan.FromMilliseconds(1500);
  private static readonly TimeSpan TrumpShown = TimeSpan.FromMilliseconds(900);

  /// <summary>The first screen's step is the first trick; the table opens as it lies there won.</summary>
  public static IReadOnlyList<FirstGameStep> Steps { get; } = Write(FirstGameTake.Written);

  private static readonly IReadOnlyList<FirstGameStep> StepsAfterTheKing = Write(FirstGameTake.KingFirst);

  /// <summary>The same steps after the learner's card on the first screen: only the card kept for later differs.</summary>
  public static IReadOnlyList<FirstGameStep> StepsAfter(FirstGameTake first) => first == FirstGameTake.KingFirst ? StepsAfterTheKing : Steps;

  /// <summary>Where hand <paramref name="hand"/> (1 to 4) starts among the <see cref="Steps"/>.</summary>
  public static int StartOf(int hand) => Steps.TakeWhile(s => s.Moment.Hand < hand).Count();

  /// <summary>The first trick on the first screen: before the learner's card, and after the last one.</summary>
  public static FirstGameTrick FirstTrick(FirstGameTake take) => Of(1, take).Tricks[0];

  private static IReadOnlyList<FirstGameLook> Cards(string cards) => FirstGameLook.Cards(cards);

  private static IReadOnlyList<FirstGameLook> On(FirstGameSpot spot, int at = 0) => [new(spot, at)];

  private static List<FirstGameStep> Write(FirstGameTake first)
  {
    var s = new Writer();

    // Hand 1: only cards. Ada's promise and trump are already made, and stay a surprise.
    s.HandAfterItsFirstTrick(1, first);
    s.Title(w => w.WinTricks);
    s.Say(w => w.HighToLow, On(FirstGameSpot.Rungs), step => step with { Ladder = CoachLadder.Ranks });
    s.Say(w => w.MeetAda, On(FirstGameSpot.Seat, Ada), step => step with { MeetAda = true });
    s.Say(w => w.FourCards, [.. FirstTrick(first).Cards.Reverse().Select(c => new FirstGameLook(FirstGameSpot.Card, Card: c))]);
    s.Gather();
    s.Play("9C", w => w.YouStart);
    s.Say(w => w.AdaWinsIt, Cards("AC"));
    s.Gather();
    s.OthersPlay();
    s.Play("QS", w => w.GotASpade);
    s.Say(w => w.BixIsHigher, Cards("AS"));
    s.Gather();
    s.OthersPlay();
    s.Say(w => w.NoSpadesLeft, On(FirstGameSpot.Hand));
    s.Play("9H", w => w.CanANineWin, Cards("KS"));
    s.Say(w => w.HeartsAreBoss, Cards("9H"));
    s.Gather();
    s.Say(w => w.CalledTrump, On(FirstGameSpot.Trump));
    var kept = first == FirstGameTake.KingFirst ? "AD" : "KD";
    s.Play(kept, w => w.TryYours(kept));
    s.Say(w => w.TheyHaveHearts, Cards("AH"));
    s.Gather();
    s.OthersPlay();
    s.Play("KC", w => w.OneCardLeft);
    s.Say(w => w.AdaSavesIt, Cards("JH"));
    s.Gather();
    s.Say(w => w.AdaPromised, On(FirstGameSpot.Flag), step => step with { HideBid = false });
    s.Score(new(w => w.PromiseKept, w => w.AdaKept, 4, Ours: true) { Recap = w => w.HighestUnlessTrump });

    // Hand 2: your own promise, and the boss suit you pick.
    s.Hand(2);
    s.Ask(w => w.YouDeal, FirstGameTap.Deal);
    s.Dealt(w => w.MakeAPromise);
    s.Say(w => w.HowManyTricks, On(FirstGameSpot.Hand));
    s.OthersBid();
    s.Say(w => w.EveryonePromises, On(FirstGameSpot.Bid, Cleo));
    s.BidOneOf(w => w.HowManyDoYouSay, [Domain.Bid.Pass, Domain.Bid.Three, Domain.Bid.Four, Domain.Bid.Five, Domain.Bid.Six, Domain.Bid.Hoss],
      fits: w => w.ThreeFits, brave: w => w.Brave, pass: w => w.CouldPass, Cards("AH AC KS"));
    s.Say(w => w.HighestPromise, On(FirstGameSpot.Bid, You));
    s.Gather();
    s.NameTrump(w => w.PickSpades, Cards("KS JS 10S"));
    s.Say(w => w.WinThree, On(FirstGameSpot.Flag));
    s.Play("JS", w => w.CanAJackWin);
    s.Say(w => w.JackOnTop, Cards("JS"));
    s.Gather();
    s.PlayOn("AH", w => w.AceOfHearts);
    s.PlayOn("9D", w => w.WeakNine);
    s.OthersPlay();
    s.PlayOn("10S", w => w.WhatBeatsAKing, Cards("KH"));
    s.Say(w => w.ThatsThree, On(FirstGameSpot.Tricks, 3));
    s.PlayOn("KS", w => w.ExtraOnes);
    s.PlayOn("AC", w => w.LastCard);
    s.Score(new(w => w.PromiseKept, w => w.YouKept, 5, Ours: true) { Recap = w => w.HighestPicksTrump });
    s.Ask(null, FirstGameTap.Timeline);   // the hand again as marbles, by itself: now a bid means something

    // Hand 3: their promise, and how to break it.
    s.Hand(3);
    s.Dealt(w => w.BreakTheirPromise);
    s.OthersBid();
    s.Say(w => w.CleoPromises, On(FirstGameSpot.Bid, Cleo));
    s.Bid(w => w.LetThemTry);
    s.OthersBid();
    s.Gather();
    s.TrumpNamed();
    s.Say(w => w.CleoPicks, On(FirstGameSpot.Trump));
    s.Say(w => w.WinThreeToBreak, On(FirstGameSpot.Flag));
    s.OthersPlay();
    s.PlayOn("9C", w => w.PlayYourClub);
    s.OthersPlay();
    s.PlayOneOf("AD", "QD", w => w.WhichStopsTheKing, FirstGameTake.QueenOnKing, w => w.KingIsHigher, w => w.StopTheKing, Cards("KD"));
    s.Say(w => w.ThatsOne, On(FirstGameSpot.Trick, 1));
    s.PlayOn("AS", w => w.YourBestCard);
    s.Say(w => w.ThatsTwo, On(FirstGameSpot.Tricks, 2));
    s.Play("10H", w => w.WillAdaHelp);
    s.Say(w => w.AdasAce, Cards("AH"));
    s.Gather();
    s.Say(w => w.TheHandStops, On(FirstGameSpot.Flag));
    s.Score(new(w => w.YouStoppedThem, w => w.TheyBroke, -4, Ours: false) { Recap = w => w.OnlyBiddersScore });

    // Hand 4: a Hoss, with cards that can't lose.
    s.Hand(4);
    s.Dealt(w => w.GoForAllSix);
    s.OthersBid();
    s.Say(w => w.AllSix, On(FirstGameSpot.Hand));
    s.Bid(w => w.TapHoss);
    s.OthersBid();
    s.Gather();
    s.NameTrump(w => w.PickHearts, Cards("JH AH KH"));
    s.Say(w => w.AdaSitsOut, On(FirstGameSpot.Seat, Ada));
    s.PlayOn("JH", w => w.WhoIsOnTop);
    s.Say(w => w.RedToo, Cards("JD"));
    s.Play("JD", w => w.RedJack);
    s.Say(w => w.ItBeatHearts, Cards("10H"));
    s.Say(w => w.BothJacks, [new(FirstGameSpot.Rung, 1), new(FirstGameSpot.Rung, 2)], step => step with { Ladder = CoachLadder.Trump });
    s.Gather();
    s.PlayOn("AH", w => w.ToGo(4, "AH"));
    s.PlayOn("KH", w => w.ToGo(3, "KH"));
    s.PlayOn("AS", w => w.ToGo(2, "AS"));
    s.PlayOn("KS", w => w.ToGo(1, "KS"));
    s.Score(new(w => w.HossMade, w => w.OnYourOwn, 12, Ours: true) { Recap = w => w.AHossIs });
    s.Ask(null, FirstGameTap.End);
    return s.Steps;
  }

  /// <summary>Writes the steps in order, keeping count of the moves already on the table.</summary>
  private sealed class Writer
  {
    private FirstGameHand _hand = All[0];
    private FirstGameTake _take;
    private int _moves;
    private int _trick;
    private bool _held;   // the last bid, or a trick's last card, is down: the table waits for Gather
    private readonly HashSet<FirstGameTap> _known = [];

    public List<FirstGameStep> Steps { get; } = [];

    private bool HideTrump => _hand.Number == 1 && _trick < 4;

    private bool AllBid => _moves == 1 + _hand.Bids.Count;

    /// <summary>A new hand, not dealt yet.</summary>
    public void Hand(int number, FirstGameTake take = FirstGameTake.Written) => (_hand, _take, _trick, _moves) = (Of(number, take), take, 0, 0);

    /// <summary>A hand whose first trick was played on the first screen: it still lies there.</summary>
    public void HandAfterItsFirstTrick(int number, FirstGameTake take)
    {
      Hand(number, take);
      _moves = FirstGameTable.MovesTo(_hand, 1);
      _held = true;
    }

    private FirstGameStep At(Func<FirstGameWords, string>? line) =>
      new(new(_hand.Number, _moves, _held, _take), line) { HideTrump = HideTrump, HideBid = _hand.Number == 1 };

    /// <summary>The table moves by itself for a moment, under the words already there.</summary>
    private void Wait(TimeSpan pause) => Steps.Add(At(null) with { Pause = pause });

    /// <summary>Words that ask for nothing: what they are about glows, and NEXT goes on.</summary>
    public void Say(Func<FirstGameWords, string> line, IReadOnlyList<FirstGameLook> look, Func<FirstGameStep, FirstGameStep>? with = null)
    {
      var step = At(line) with { Tap = FirstGameTap.Next, Look = look };
      Steps.Add(with is null ? step : with(step));
    }

    public void Ask(Func<FirstGameWords, string>? line, FirstGameTap tap, Func<FirstGameStep, FirstGameStep>? with = null)
    {
      var step = At(line) with { Tap = tap, Known = !_known.Add(tap) };
      Steps.Add(with is null ? step : with(step));
    }

    public void Score(FirstGameScore score) => Ask(null, FirstGameTap.Score, step => step with { Score = score, HideBid = false, HideTrump = false });

    /// <summary>The hand's title, for as long as a deal takes.</summary>
    public void Title(Func<FirstGameWords, string> title) => Steps.Add(At(null) with { Title = title, Pause = DealLanded });

    public void Dealt(Func<FirstGameWords, string> title)
    {
      _moves = 1;
      Title(title);
    }

    /// <summary>The bids, or the trick, held on the table until now go to their winner.</summary>
    public void Gather()
    {
      var bids = AllBid;
      _held = false;
      if (!bids)
        _trick++;
      Wait(bids ? BidsGathered : TrickGathered);
    }

    /// <summary>The others' bids, up to the learner's own or to the end of the bidding.</summary>
    public void OthersBid()
    {
      while (!AllBid && _hand.Bids[_moves - 1].Seat != You)
        BidLands();
    }

    public void Bid(Func<FirstGameWords, string> line, IReadOnlyList<FirstGameLook>? look = null)
    {
      Ask(line, FirstGameTap.Bid, step => step with { Bid = _hand.Bids[_moves - 1].Bid, Look = look ?? [] });
      BidLands();
    }

    /// <summary>
    /// The learner's own bid, any that may be made. The hand's own is said to be a good one and why; the others hear why it is
    /// the safer one, and tap it.
    /// </summary>
    public void BidOneOf(Func<FirstGameWords, string> line, IReadOnlyList<Bid> open,
      Func<FirstGameWords, string> fits, Func<FirstGameWords, string> brave, Func<FirstGameWords, string> pass, IReadOnlyList<FirstGameLook> look)
    {
      var good = _hand.Bids[_moves - 1].Bid;
      FirstGameStep Again(Bid bid) => At(bid == Domain.Bid.Pass ? pass : brave) with { Tap = FirstGameTap.Bid, Bid = good, Look = look };
      Ask(line, FirstGameTap.Bid, step => step with
      {
        Choices = [.. open.Select(bid => new FirstGameChoice([bid == good ? At(fits) with { Tap = FirstGameTap.Next, Look = look } : Again(bid)]) { Bid = bid })],
      });
      BidLands();
    }

    private void BidLands()
    {
      _moves++;
      _held = AllBid;
      Wait(BetweenBids);
    }

    public void NameTrump(Func<FirstGameWords, string> line, IReadOnlyList<FirstGameLook> look)
    {
      Ask(line, FirstGameTap.Suit, step => step with { Suit = _hand.Trump, Look = look });
      TrumpNamed();
    }

    public void TrumpNamed()
    {
      _moves++;
      Wait(TrumpShown);
    }

    /// <summary>The cards before the learner's, one after another; or, once the learner has played, the ones after it.</summary>
    public void OthersPlay()
    {
      var trick = _hand.Tricks[_trick];
      for (var played = _moves - FirstGameTable.MovesTo(_hand, _trick); played < trick.Cards.Count && _hand.SeatOf(trick.Leader, played) != You; played++)
        CardLands(played + 1 == trick.Cards.Count);
    }

    /// <summary>The learner's card, then the others': the trick stays on the table, all its cards down.</summary>
    public void Play(string card, Func<FirstGameWords, string> ask, IReadOnlyList<FirstGameLook>? look = null)
    {
      Ask(ask, FirstGameTap.Card, step => step with { Card = Card.Parse(card), Look = look ?? [] });
      TrickEnds();
    }

    /// <summary>The learner's card lands, then the others'.</summary>
    private void TrickEnds()
    {
      CardLands(_moves + 1 == FirstGameTable.MovesTo(_hand, _trick + 1));
      if (!_held)
        OthersPlay();
    }

    /// <summary>
    /// Two cards that may both be played. With the <paramref name="weaker"/> one the trick is seen to go to the others
    /// (<paramref name="take"/>), then the card is taken back and the better one played: the hand goes on as written.
    /// </summary>
    public void PlayOneOf(string better, string weaker, Func<FirstGameWords, string> ask, FirstGameTake take,
      Func<FirstGameWords, string> lost, Func<FirstGameWords, string> again, IReadOnlyList<FirstGameLook> look)
    {
      var aside = new Writer { _hand = Of(_hand.Number, take), _take = take, _trick = _trick, _moves = _moves };
      aside.TrickEnds();
      aside.Ask(lost, FirstGameTap.TakeBack, step => step with { Look = look });
      aside.Steps.Add(At(again) with { Tap = FirstGameTap.Card, Card = Card.Parse(better), Look = look });
      Ask(ask, FirstGameTap.Card, step => step with
      {
        Look = look,
        Choices = [new([]) { Card = Card.Parse(better) }, new(aside.Steps) { Card = Card.Parse(weaker) }],
      });
      TrickEnds();
      SeenThenGathered();
    }

    /// <summary>A trick that says nothing new: it is seen, and gathered by itself.</summary>
    public void PlayOn(string card, Func<FirstGameWords, string> ask, IReadOnlyList<FirstGameLook>? look = null)
    {
      Play(card, ask, look);
      SeenThenGathered();
    }

    private void SeenThenGathered()
    {
      Steps[^1] = Steps[^1] with { Pause = TrickSeen };
      Gather();
    }

    private void CardLands(bool last)
    {
      _moves++;
      _held = last;
      Wait(BetweenCards);
    }
  }
}
