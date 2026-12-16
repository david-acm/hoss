using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Text;

namespace Hoss.Ui.Table;

/// <summary>The LEARN TO PLAY coach's steps, one hand from the deal to the score, in this order.</summary>
public enum CoachTip
{
  Seats,
  Deal,
  Bidding,
  YourBid,
  Hoss,
  Trump,
  Ladder,
  OtherSuits,
  Lead,
  Follow,
  Scoring,
}

/// <summary>Which part of the trump ladder the felt shows: the trump suit high to low, or the other suits.</summary>
public enum CoachLadder
{
  Trump,
  OtherSuits,
}

/// <summary>
/// What a coach step points at: the one sensible bid, suit or card (advice: anything legal still plays), the cards in
/// the hand worth a look, a seat, the DEAL button, or the seating intro's tags.
/// </summary>
public sealed record CoachFocus
{
  public Bid? Bid { get; init; }

  public Suit? Suit { get; init; }

  /// <summary>The cards in the hand that glow (one suggested card, or every trump while the ladder shows).</summary>
  public IReadOnlySet<Card> Cards { get; init; } = new HashSet<Card>();

  public int? Seat { get; init; }

  public bool Deal { get; init; }

  /// <summary>The seating intro: YOUR PARTNER and THEM under the badges.</summary>
  public bool Seats { get; init; }
}

/// <summary>
/// One coach step: a title, about a dozen words, and maybe a smaller note. An info step waits for GOT IT (or NEXT); an
/// action step (<see cref="OnMove"/>) has no button and is over when the player makes the move. <see cref="Ladder"/> puts
/// the trump ladder on the felt, and while it shows the page holds the bots (the lesson hold).
/// </summary>
public sealed record CoachLine(CoachTip Tip, string Title, string Text)
{
  public string? Note { get; init; }

  public bool OnMove { get; init; }

  public bool Last { get; init; }

  public CoachFocus? Focus { get; init; }

  public CoachLadder? Ladder { get; init; }

  /// <summary>The words the step is in (the view's language; the coach sets them).</summary>
  public CoachWords Words { get; init; } = global::Hoss.Ui.Text.Words.English.Coach;

  /// <summary>The step's button: PLAY ON ends the lesson, NEXT leads on to the ladder's second part, else GOT IT; none for an action step.</summary>
  public string? Button => ButtonIn(Words);

  /// <summary>The step's button in <paramref name="words"/>: null on a move, else PLAY ON, NEXT or GOT IT.</summary>
  public string? ButtonIn(CoachWords words) => OnMove ? null : Last ? words.PlayOn : Ladder == CoachLadder.Trump ? words.Next : words.GotIt;

  /// <summary>The bots wait while this step shows (it covers the felt).</summary>
  public bool HoldsBots => Ladder is not null;
}

/// <summary>
/// The LEARN TO PLAY coach (owner decisions 1 and 2026-12-16, behind the <c>LearnMode</c> flag): the step that fits the
/// table's moment, among those not yet taken, each tied to a moment of the hand (a predicate on <see cref="TableView"/>),
/// so a step whose moment has passed is dropped (<see cref="Fits"/>). The lesson is a real game with a random deal, so
/// every line is worded from what happened, and each suggestion (the bid, the trump, the card) comes from the shared
/// rules (<see cref="HandStrength"/>, <see cref="Trumps"/>) over the server's legal sets (<see cref="TableView.LegalBids"/>,
/// <see cref="TableView.Playable"/>) and its winning seat. Suggestions are advice, never a promise. Pure.
/// </summary>
public static class Coach
{
  /// <summary>How many steps a lesson has at most (the bubble's progress dots).</summary>
  public static int Steps { get; } = Enum.GetValues<CoachTip>().Length;

  /// <summary>The first step not in <paramref name="seen"/> whose moment is now, or null.</summary>
  public static CoachLine? Next(TableView view, IReadOnlySet<CoachTip> seen) =>
    Enum.GetValues<CoachTip>().Where(tip => !seen.Contains(tip)).Select(tip => Line(tip, view, seen)).FirstOrDefault(line => line is not null);

  /// <summary>Whether <paramref name="tip"/>'s moment is still on (a step on screen whose moment passed is dropped).</summary>
  public static bool Fits(CoachTip tip, TableView view, IReadOnlySet<CoachTip> seen) => Line(tip, view, seen) is not null;

  private static CoachLine? Line(CoachTip tip, TableView view, IReadOnlySet<CoachTip> seen) =>
    Step(tip, view, seen) is { } line ? line with { Words = view.Words.Coach } : null;

  private static CoachLine? Step(CoachTip tip, TableView view, IReadOnlySet<CoachTip> seen)
  {
    var c = view.Words.Coach;
    if (!view.Seated)
      return null;
    // The lesson is one hand: once it is scored, only the score is left to explain (never a later hand's moments).
    if (FirstHand(view) is not null && tip != CoachTip.Scoring)
      return null;
    return tip switch
    {
      CoachTip.Seats when BeforeTheFirstDeal(view) => Seats(view),
      CoachTip.Deal when BeforeTheFirstDeal(view) && view.IsDealer => new(tip, c.DealTitle, c.Deal)
      {
        OnMove = true,
        Focus = new() { Deal = true },
      },
      CoachTip.Bidding when view.Stage == GameStage.Bidding && !view.IsMyBid => new(tip, c.BiddingTitle, c.Bidding) { Note = c.BiddingNote },
      CoachTip.YourBid when view.IsMyBid => YourBid(view),
      CoachTip.Hoss when view.Game.LoneSeat is { } lone && FirstTrickAhead(view) => Hoss(view, lone),
      CoachTip.Trump when view.NamesTrump => NameTrump(view),
      CoachTip.Trump when view.Stage == GameStage.SelectingTrump && view.Game.WinningBid is { } won => new(tip, c.NamingTrumpTitle, c.NamesTrump(view.NameOf(won.Seat))) { Focus = new() { Seat = won.Seat } },
      CoachTip.Ladder when FirstTrick(view) is { } trump => TrumpLadder(view, trump),
      CoachTip.OtherSuits when FirstTrick(view) is { } trump && seen.Contains(CoachTip.Ladder) => OtherSuits(view, trump),
      CoachTip.Lead when view.IsMyTurn && view.CurrentPlays.Count == 0 && view.Trump is { } trump => Lead(view, trump),
      CoachTip.Follow when view.IsMyTurn && view.Led is { } led && view.Trump is { } trump => Follow(view, led, trump),
      CoachTip.Scoring when FirstHand(view) is { } first => Scoring(view, first),
      _ => null,
    };
  }

  /// <summary>
  /// The lesson's hand once it is scored: the hand's history (the next deal clears <see cref="GameResponse.LastHand"/>,
  /// often before the learner has closed the summary), else the last hand. Null while it is being played.
  /// </summary>
  private static (Team Bidders, Bid Bid, int Tricks, int Points)? FirstHand(TableView view) =>
    view.Game.History.OrderBy(h => h.HandNumber).FirstOrDefault() is { } first
      ? (first.BiddingTeam, first.Bid, first.BidderTricks, first.BiddingTeam == Team.NorthSouth ? first.NorthSouthPoints : first.EastWestPoints)
      : view.Game.LastHand is { } last
        ? (last.BiddingTeam, last.WinningBid.Bid, last.BiddingTeam == Team.NorthSouth ? last.Tricks.NorthSouth : last.Tricks.EastWest, last.Points)
        : null;

  private static bool BeforeTheFirstDeal(TableView view) => view.Stage == GameStage.ReadyToDeal && view.Game.HandNumber == 0;

  /// <summary>Trump is named and the first trick is not yet taken: the moment to show the ladder.</summary>
  private static Suit? FirstTrick(TableView view) =>
    view.Stage == GameStage.Playing && view.Game.TricksTaken.NorthSouth + view.Game.TricksTaken.EastWest == 0 ? view.Trump : null;

  private static bool FirstTrickAhead(TableView view) =>
    view.Stage is GameStage.SelectingTrump or GameStage.Exchanging || FirstTrick(view) is not null;

  private static CoachLine Seats(TableView view)
  {
    var c = view.Words.Coach;
    var partner = view.NameOf(view.SeatAt(SeatPosition.Top));
    var left = view.NameOf(view.SeatAt(SeatPosition.Left));
    var right = view.NameOf(view.SeatAt(SeatPosition.Right));
    return new(CoachTip.Seats, c.SeatsTitle, c.Seats(partner, left, right))
    {
      Note = view.IsDealer ? c.YouDealFirst : null,
      Focus = new() { Seats = true },
    };
  }

  private static CoachLine YourBid(TableView view)
  {
    var hand = view.Hand;
    var trump = HandStrength.Best(hand, HandStrength.Tricks);
    var about = (int)Math.Round(HandStrength.Tricks(hand, trump), MidpointRounding.AwayFromZero);
    var legal = view.LegalBids;
    var numbers = legal.Where(b => b is >= Bid.One and <= Bid.Six).ToList();
    var high = view.HighBid;
    var partner = view.SeatAt(SeatPosition.Top);
    var c = view.Words.Coach;

    var (bid, text) = (legal.Contains(Bid.Pass), high) switch
    {
      (false, _) => (numbers.Count > 0 ? numbers[0] : legal[0], c.MustBid(First(view, numbers, legal))),
      (true, { Bid: Bid.Hoss or Bid.DoubleHoss } hoss) => (Bid.Pass, c.PassOnHoss(view.NameOf(hoss.Seat))),
      (true, { } h) when h.Seat == partner => (Bid.Pass, c.PartnerHasTheBid(view.NameOf(partner))),
      _ when numbers.Count == 0 || (int)numbers[0] > about =>
        (Bid.Pass, high is { } beat ? c.NotEnough(about, view.W.Bid(beat.Bid)) : c.TooFew(about)),
      _ when view.IsDealer => (numbers[0], c.DealerBids(about, CardText.Symbol(trump), (int)numbers[0])),
      _ => ((Bid)Math.Min(about, HandScore.TricksPerHand), c.Bid(about, CardText.Symbol(trump), Math.Min(about, HandScore.TricksPerHand))),
    };
    return new(CoachTip.YourBid, c.YourBidTitle, text)
    {
      Note = c.HossNote,
      OnMove = true,
      Focus = new() { Bid = bid },
    };
  }

  private static string First(TableView view, List<Bid> numbers, IReadOnlyList<Bid> legal) =>
    numbers.Count > 0 ? ((int)numbers[0]).ToString() : view.W.Bid(legal[0]);

  private static CoachLine Hoss(TableView view, int lone)
  {
    var mine = lone == view.MySeat;
    var points = view.Game.WinningBid?.Bid == Bid.DoubleHoss ? 24 : 12;
    var c = view.Words.Coach;
    return new(CoachTip.Hoss, c.HossTitle, mine ? c.YouWentHoss : c.WentHoss(view.NameOf(lone)))
    {
      Note = c.HossPoints(points),
      Focus = new() { Seat = lone },
    };
  }

  private static CoachLine NameTrump(TableView view)
  {
    var best = HandStrength.Best(view.Hand, HandStrength.Tricks);
    var c = view.Words.Coach;
    return new(CoachTip.Trump, c.NameTrumpTitle, c.NameTrump(view.W.SuitName(best)))
    {
      Note = c.NameTrumpNote,
      OnMove = true,
      Focus = new() { Suit = best, Cards = view.Hand.Where(c => Trumps.IsTrump(c, best)).ToHashSet() },
    };
  }

  private static CoachLine TrumpLadder(TableView view, Suit trump) =>
    new(CoachTip.Ladder, view.Words.Coach.TrumpIs(view.W.SuitName(trump).ToUpperInvariant(), CardText.Symbol(trump)), view.Words.Coach.Ladder)
    {
      Ladder = CoachLadder.Trump,
      Focus = new() { Cards = view.Hand.Where(c => Trumps.IsTrump(c, trump)).ToHashSet() },
    };

  private static CoachLine OtherSuits(TableView view, Suit trump) =>
    new(CoachTip.OtherSuits, view.Words.Coach.OtherSuitsTitle, view.Words.Coach.OtherSuits(view.W.SuitName(Trumps.SameColour(trump))))
    {
      Note = view.Words.Coach.OtherSuitsNote,
      Ladder = CoachLadder.OtherSuits,
    };

  private static CoachLine Lead(TableView view, Suit trump)
  {
    var cards = view.Playable;
    var ourBid = view.Game.WinningBid is { } won && view.IsUs(won.Seat);
    var topTrump = cards.Where(c => Trumps.IsTrump(c, trump)).OrderByDescending(c => Trumps.Strength(c, trump)).FirstOrDefault();
    var ace = cards.Where(c => !Trumps.IsTrump(c, trump) && c.Rank == Rank.Ace).FirstOrDefault();

    var c = view.Words.Coach;
    var (card, text) = (ourBid, topTrump, ace) switch
    {
      (true, { } t, _) => (t, c.LeadTrump(Short(t))),
      (_, _, { } a) => (a, c.LeadAce(Short(a))),
      _ => (Lowest(cards, trump, led: null), c.LeadLowest(Short(Lowest(cards, trump, led: null)))),
    };
    return new(CoachTip.Lead, c.LeadTitle, text) { OnMove = true, Focus = new() { Cards = new HashSet<Card> { card } } };
  }

  private static CoachLine Follow(TableView view, Suit led, Suit trump)
  {
    var symbol = CardText.Symbol(led);
    var plays = view.CurrentPlays.Select(p => p.Card).ToList();
    var partner = view.SeatAt(SeatPosition.Top);
    var partnerWins = view.Game.WinningSeat == partner;   // the server says who is winning the trick so far
    var cards = view.Playable;
    var c = view.Words.Coach;
    var start = view.MustFollow ? c.MustFollow(symbol) : c.CantFollow(symbol);

    Card card;
    string advice;
    if (partnerWins)
    {
      card = Lowest(cards, trump, led);
      advice = c.PartnerWinning(view.NameOf(partner), Short(card));
    }
    else if (cards.Where(c => Trumps.WinningPlay([.. plays, c], trump) == plays.Count).ToList() is { Count: > 0 } winners)
    {
      card = Lowest(winners, trump, led);
      advice = view.MustFollow || !Trumps.IsTrump(card, trump) ? c.CanTake(Short(card)) : c.TrumpIt(Short(card));
    }
    else
    {
      card = Lowest(cards, trump, led);
      advice = c.CantTake(Short(card));
    }
    return new(CoachTip.Follow, c.FollowTitle, $"{start} {advice}") { OnMove = true, Focus = new() { Cards = new HashSet<Card> { card } } };
  }

  private static CoachLine Scoring(TableView view, (Team Bidders, Bid Bid, int Tricks, int Points) hand)
  {
    var ours = hand.Bidders == view.Us;
    var points = hand.Points >= 0 ? $"+{hand.Points}" : $"−{-hand.Points}";
    var c = view.Words.Coach;
    return new(CoachTip.Scoring, c.ScoringTitle, c.Scoring(ours, view.W.Bid(hand.Bid), hand.Tricks, points))
    {
      Note = c.ScoringNote,
      Last = true,
    };
  }

  /// <summary>The weakest card for this trick: a card that cannot win first, then the lowest rank.</summary>
  private static Card Lowest(IEnumerable<Card> cards, Suit trump, Suit? led) =>
    cards.OrderBy(c => Trumps.Strength(c, trump, led)).ThenBy(c => Trumps.Strength(c, trump)).First();

  private static string Short(Card card) => CardText.Short(card);
}
