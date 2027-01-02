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

  /// <summary>NEXT, under words that ask for nothing else: the learner goes on when they have read them.</summary>
  Next,

  /// <summary>TAKE IT BACK: the weaker of two cards comes back to the hand, and nothing is lost.</summary>
  TakeBack,
}

/// <summary>Something on the table that the words can be about.</summary>
public enum FirstGameSpot
{
  /// <summary>A card, on the felt or in the learner's hand.</summary>
  Card,

  /// <summary>Our tricks on the score bar, as many as said.</summary>
  Tricks,

  /// <summary>The promise's flag on the score bar.</summary>
  Flag,

  /// <summary>A card of the boss suit's row, high to low (<see cref="FirstGameStep.Ladder"/>).</summary>
  Rung,
}

/// <summary>One thing the words are about: it glows, and a finger points at the first of them.</summary>
/// <param name="At">How many tricks, or the number of the rung.</param>
public readonly record struct FirstGameLook(FirstGameSpot Spot, int At = 0, Card? Card = null)
{
  public static IReadOnlyList<FirstGameLook> Cards(string cards) => [.. cards.Split(' ').Select(c => new FirstGameLook(FirstGameSpot.Card, Card: Domain.Card.Parse(c)))];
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
}

/// <summary>One mission of the path: a few steps about one thing. Its number, 1 to 5, is its place on the path.</summary>
/// <param name="Name">What the device keeps when it is done (<see cref="LessonPlace.Finished"/>): never changed, nor given to another mission.</param>
/// <param name="Before">The taps made before the table opens: the first mission starts on the first screen.</param>
public sealed record FirstGameMission(int Number, string Name, IReadOnlyList<FirstGameStep> Steps, int Before = 0)
{
  /// <summary>How many taps it takes, where a choice adds none: with the weaker card, taking it back isn't counted.</summary>
  public int Taps { get; } = Before + Steps.Sum(TapsIn);

  /// <summary>
  /// What the mission asks, step by step. A place saved on the device goes with it, so after an edit the mission starts over and
  /// never opens on another step than the one it was left at.
  /// </summary>
  public string Shape { get; } = string.Concat(Steps.Select(s => $"{s.Moment.Moves}{(s.Tap is { } tap ? tap.ToString()[0] : '-')}{string.Concat(s.Choices.Select(c => c.Aside.Count))}"));

  /// <summary>The step at <paramref name="stop"/>, or null where there is none.</summary>
  public FirstGameStep? StepAt(LessonStop stop) => Steps.ElementAtOrDefault(stop.At) is { } step && stop.Aside is { } aside
    ? step.Choices.ElementAtOrDefault(stop.Answer)?.Aside.ElementAtOrDefault(aside)
    : Steps.ElementAtOrDefault(stop.At);

  /// <summary>How many of its taps come before the one at <paramref name="stop"/>.</summary>
  public int TapsBefore(LessonStop stop) => Before + Steps.Take(stop.At).Sum(TapsIn) + (stop.Aside is null ? 0 : 1);

  /// <summary>Its own tap, and those that every answer adds: each bid hears why 3 is a good one.</summary>
  private static int TapsIn(FirstGameStep step) =>
    step.Tap is null ? 0 : 1 + (step.Choices.Count == 0 ? 0 : step.Choices.Min(c => c.Aside.Count(a => a.Tap is not null)));
}

/// <summary>
/// The first game, step by step: five missions cut from four fixed hands, one tap at a time (three times the learner chooses
/// which), a word for each thing right after it has been seen. The order is the lesson: win tricks, then trump, a promise of
/// their own, breaking the other team's, and a Hoss. A mission ends once its point is made, not with its hand.
/// Pure: the page (Pages/Learn) runs the clock.
/// </summary>
public static class FirstGameScript
{
  // Before the missions, which are written with them: statics are set in the order they stand here.
  private static readonly TimeSpan BeforeTheDeal = TimeSpan.FromMilliseconds(600);
  private static readonly TimeSpan BetweenCards = TimeSpan.FromMilliseconds(650);
  private static readonly TimeSpan BetweenBids = TimeSpan.FromMilliseconds(900);
  private static readonly TimeSpan TrickSeen = TimeSpan.FromMilliseconds(1500);
  private static readonly TimeSpan TrickGathered = TimeSpan.FromMilliseconds(900);
  private static readonly TimeSpan DealLanded = TimeSpan.FromMilliseconds(2200);
  private static readonly TimeSpan BidsGathered = TimeSpan.FromMilliseconds(1500);
  private static readonly TimeSpan TrumpShown = TimeSpan.FromMilliseconds(900);

  /// <summary>The five missions, as they go after the ace on the first screen.</summary>
  public static IReadOnlyList<FirstGameMission> Missions { get; } = Write(FirstGameTake.Written);

  private static readonly IReadOnlyList<FirstGameMission> MissionsAfterTheKing = Write(FirstGameTake.KingFirst);

  /// <summary>The same missions after the learner's card on the first screen: only the card kept for later differs.</summary>
  public static IReadOnlyList<FirstGameMission> MissionsAfter(FirstGameTake first) => first == FirstGameTake.KingFirst ? MissionsAfterTheKing : Missions;

  /// <summary>The first trick on the first screen: before the learner's card, and after the last one.</summary>
  public static FirstGameTrick FirstTrick(FirstGameTake take) => Of(1, take).Tricks[0];

  /// <summary>The learner's own card in it, which won it: the ace, or the king.</summary>
  public static Card WonWith(FirstGameTake take) => FirstTrick(take).Cards[2];

  private static IReadOnlyList<FirstGameLook> Cards(string cards) => FirstGameLook.Cards(cards);

  private static IReadOnlyList<FirstGameLook> On(FirstGameSpot spot, int at = 0) => [new(spot, at)];

  private static IReadOnlyList<FirstGameMission> Write(FirstGameTake first)
  {
    var known = new HashSet<FirstGameTap>();

    // 1, win tricks: only cards. The table opens on the trick won on the first screen; Ada's promise and trump are made, and hidden.
    var s = new Writer(known);
    s.HandAfterItsFirstTrick(1, first);
    s.Settle();
    s.Gather();
    s.Play("9C", w => w.ATrickIs, with: step => step with { Ladder = CoachLadder.Ranks });
    s.Say(w => w.AdaWinsIt, Cards("AC"), step => step with { MeetAda = true });
    s.Gather();
    s.OthersPlay();
    s.Play("QS", w => w.GotASpade);
    s.Say(w => w.BixIsHigher, Cards("AS"));
    var tricks = new FirstGameMission(1, "trick", s.Steps, Before: 2);

    // 2, the boss suit: the same hand goes on, and a 9 beats a king.
    s = new Writer(known);
    s.HandFromTrick(1, 3, first);
    s.Settle();
    s.OthersPlay();
    s.Play("9H", w => w.CanANineWin, Cards("KS"));
    s.Say(w => w.HeartsAreBoss, Cards("9H"));
    s.Gather();
    var kept = first == FirstGameTake.KingFirst ? "AD" : "KD";
    s.Play(kept, w => w.TryYours(kept));
    s.Say(w => w.TheyHaveHearts, Cards("AH"));
    s.Gather();
    s.OthersPlay();
    s.Play("KC", w => w.OneCardLeft);
    s.Say(w => w.AdaSavesIt, Cards("JH"));
    var boss = new FirstGameMission(2, "trump", s.Steps);

    // 3, a promise of your own, and the boss suit you pick. It ends as the promise is kept.
    s = new Writer(known);
    s.NewHand(2, w => w.MissionNames[2]);
    s.OthersBid();
    s.BidOneOf(w => w.HowManyDoYouSay, [Domain.Bid.Pass, Domain.Bid.Three, Domain.Bid.Four, Domain.Bid.Five, Domain.Bid.Six, Domain.Bid.Hoss],
      fits: w => w.ThreeFits, brave: w => w.Brave, pass: w => w.CouldPass, Cards("AH AC KS"));
    s.Gather();
    s.NameTrump(w => w.PickSpades, Cards("KS JS 10S"));
    s.Play("JS", w => w.CanAJackWin);
    s.Say(w => w.JackOnTop, Cards("JS"));
    s.Gather();
    s.PlayOn("AH", w => w.AceOfHearts);
    s.PlayOn("AC", w => w.AceOfClubs);
    s.Say(w => w.ThatsThree, On(FirstGameSpot.Tricks, 3));
    var promise = new FirstGameMission(3, "bid", s.Steps);

    // 4, their promise, and how to break it. Cleo has bid, named clubs and won the first trick.
    s = new Writer(known);
    s.HandFromTrick(3, 1);
    s.Say(w => w.WinThreeToBreak, On(FirstGameSpot.Flag));
    s.OthersPlay();
    s.PlayOneOf("AD", "QD", w => w.WhichStopsTheKing, FirstGameTake.QueenOnKing, w => w.KingIsHigher, w => w.StopTheKing, Cards("KD"));
    s.PlayOn("AS", w => w.YourBestCard);
    s.Play("10H", w => w.WillAdaHelp);
    s.Say(w => w.AdasAce, Cards("AH"));
    var set = new FirstGameMission(4, "set", s.Steps);

    // 5, a Hoss, with cards that can't lose. The last four play by themselves.
    s = new Writer(known);
    s.NewHand(4, w => w.MissionNames[4]);
    s.OthersBid();
    s.Bid(w => w.TapHoss);
    s.OthersBid();
    s.Gather();
    s.NameTrump(w => w.PickHearts, Cards("JH AH KH"));
    s.PlayOn("JH", w => w.WhoIsOnTop);
    s.Play("JD", w => w.RedJack);
    s.Say(w => w.BothJacks, [new(FirstGameSpot.Rung, 1), new(FirstGameSpot.Rung, 2)], step => step with { Ladder = CoachLadder.Trump });
    s.Gather();
    s.PlayOn("AH", w => w.FourToGo);
    s.TheRestByThemselves();
    return [tricks, boss, promise, set, new(5, "hoss", s.Steps)];
  }

  /// <summary>Writes the steps in order, keeping count of the moves already on the table.</summary>
  /// <param name="known">The kinds of move made so far in the whole lesson.</param>
  private sealed class Writer(HashSet<FirstGameTap> known)
  {
    private FirstGameHand _hand = All[0];
    private FirstGameTake _take;
    private int _moves;
    private int _trick;
    private bool _held;   // the last bid, or a trick's last card, is down: the table waits for Gather
    public List<FirstGameStep> Steps { get; } = [];

    /// <summary>In the first hand trump shows as the 9 beats the king, which is when it gets its name.</summary>
    private bool HideTrump => _hand.Number == 1 && (_trick < 3 || _trick == 3 && !_held);

    private bool AllBid => _moves == 1 + _hand.Bids.Count;

    /// <summary>A hand from its deal, with the mission's name over the felt for as long as the deal takes.</summary>
    public void NewHand(int number, Func<FirstGameWords, string> title)
    {
      _hand = Of(number, FirstGameTake.Written);
      Settle();
      _moves = 1;
      Steps.Add(At(null) with { Title = title, Pause = DealLanded });
    }

    /// <summary>A hand already under way: its first <paramref name="tricks"/> are played and gathered.</summary>
    public void HandFromTrick(int number, int tricks, FirstGameTake take = FirstGameTake.Written) =>
      (_hand, _take, _trick, _moves) = (Of(number, take), take, tricks, FirstGameTable.MovesTo(Of(number, take), tricks));

    /// <summary>A hand whose first trick was played on the first screen: it still lies there.</summary>
    public void HandAfterItsFirstTrick(int number, FirstGameTake take)
    {
      HandFromTrick(number, 1, take);
      (_trick, _held) = (0, true);
    }

    private FirstGameStep At(Func<FirstGameWords, string>? line) =>
      new(new(_hand.Number, _moves, _held, _take), line) { HideTrump = HideTrump, HideBid = _hand.Number == 1 };

    /// <summary>The table moves by itself for a moment, under the words already there.</summary>
    private void Wait(TimeSpan pause) => Steps.Add(At(null) with { Pause = pause });

    /// <summary>The table as the mission finds it, before anything on it moves.</summary>
    public void Settle() => Wait(BeforeTheDeal);

    /// <summary>Words that ask for nothing: what they are about glows, and NEXT goes on.</summary>
    public void Say(Func<FirstGameWords, string> line, IReadOnlyList<FirstGameLook> look, Func<FirstGameStep, FirstGameStep>? with = null)
    {
      var step = At(line) with { Tap = FirstGameTap.Next, Look = look };
      Steps.Add(with is null ? step : with(step));
    }

    public void Ask(Func<FirstGameWords, string>? line, FirstGameTap tap, Func<FirstGameStep, FirstGameStep>? with = null)
    {
      var step = At(line) with { Tap = tap, Known = !known.Add(tap) };
      Steps.Add(with is null ? step : with(step));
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
    /// The learner's own bid, any that may be made. Each answer hears why the hand's own is a good one, and that is what goes on
    /// the table.
    /// </summary>
    public void BidOneOf(Func<FirstGameWords, string> line, IReadOnlyList<Bid> open,
      Func<FirstGameWords, string> fits, Func<FirstGameWords, string> brave, Func<FirstGameWords, string> pass, IReadOnlyList<FirstGameLook> look)
    {
      Ask(line, FirstGameTap.Bid, step => step with
      {
        Choices = [.. open.Select(bid => new FirstGameChoice([At(bid == Domain.Bid.Pass ? pass : bid == _hand.Bids[_moves - 1].Bid ? fits : brave) with { Tap = FirstGameTap.Next, Look = look }]) { Bid = bid })],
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
    public void Play(string card, Func<FirstGameWords, string> ask, IReadOnlyList<FirstGameLook>? look = null, Func<FirstGameStep, FirstGameStep>? with = null)
    {
      Ask(ask, FirstGameTap.Card, step => (with ?? (same => same))(step with { Card = Card.Parse(card), Look = look ?? [] }));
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
      var aside = new Writer(known) { _hand = Of(_hand.Number, take), _take = take, _trick = _trick, _moves = _moves };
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

    /// <summary>The tricks that are left, the learner's cards too; the last one stays on the table.</summary>
    public void TheRestByThemselves()
    {
      while (_trick < _hand.Tricks.Count)
      {
        var cards = _hand.Tricks[_trick].Cards.Count;
        for (var i = 1; i <= cards; i++)
          CardLands(i == cards);
        Steps[^1] = Steps[^1] with { Pause = TrickSeen };
        if (_trick == _hand.Tricks.Count - 1)
          return;
        Gather();
      }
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
