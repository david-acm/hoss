using Hoss.Domain;
using Hoss.Features.GetGame;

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

  /// <summary>The step's button: PLAY ON ends the lesson, NEXT leads on to the ladder's second part, else GOT IT; none for an action step.</summary>
  public string? Button => OnMove ? null : Last ? "PLAY ON" : Ladder == CoachLadder.Trump ? "NEXT" : "GOT IT";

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

  private static CoachLine? Line(CoachTip tip, TableView view, IReadOnlySet<CoachTip> seen)
  {
    if (!view.Seated)
      return null;
    // The lesson is one hand: once it is scored, only the score is left to explain (never a later hand's moments).
    if (FirstHand(view) is not null && tip != CoachTip.Scoring)
      return null;
    return tip switch
    {
      CoachTip.Seats when BeforeTheFirstDeal(view) => Seats(view),
      CoachTip.Deal when BeforeTheFirstDeal(view) && view.IsDealer => new(tip, "DEAL", "You deal this hand: tap DEAL to give everyone 6 cards.")
      {
        OnMove = true,
        Focus = new() { Deal = true },
      },
      CoachTip.Bidding when view.Stage == GameStage.Bidding && !view.IsMyBid => new(tip, "BIDDING",
        "Each player bids how many of the 6 tricks their team will take.") { Note = "The highest bid names trump." },
      CoachTip.YourBid when view.IsMyBid => YourBid(view),
      CoachTip.Hoss when view.Game.LoneSeat is { } lone && FirstTrickAhead(view) => Hoss(view, lone),
      CoachTip.Trump when view.NamesTrump => NameTrump(view),
      CoachTip.Trump when view.Stage == GameStage.SelectingTrump && view.Game.WinningBid is { } won => new(tip, "NAMING TRUMP",
        $"{view.NameOf(won.Seat)} won the bid, so {view.NameOf(won.Seat)} names trump.") { Focus = new() { Seat = won.Seat } },
      CoachTip.Ladder when FirstTrick(view) is { } trump => TrumpLadder(view, trump),
      CoachTip.OtherSuits when FirstTrick(view) is { } trump && seen.Contains(CoachTip.Ladder) => OtherSuits(trump),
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
    var partner = view.NameOf(view.SeatAt(SeatPosition.Top));
    var left = view.NameOf(view.SeatAt(SeatPosition.Left));
    var right = view.NameOf(view.SeatAt(SeatPosition.Right));
    return new(CoachTip.Seats, "YOUR TABLE", $"{partner} sits across from you: your partner. {left} and {right} are the other team.")
    {
      Note = view.IsDealer ? "You deal first." : null,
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

    var (bid, text) = (legal.Contains(Bid.Pass), high) switch
    {
      (false, _) => (numbers.Count > 0 ? numbers[0] : legal[0], $"Everyone passed, so you must bid. Bid {First(numbers, legal)}: the least allowed."),
      (true, { Bid: Bid.Hoss or Bid.DoubleHoss } hoss) => (Bid.Pass, $"{view.NameOf(hoss.Seat)} went Hoss: pass, and try to take one trick."),
      (true, { } h) when h.Seat == partner => (Bid.Pass, $"{view.NameOf(partner)} has the high bid: pass and let your team play it."),
      _ when numbers.Count == 0 || (int)numbers[0] > about =>
        (Bid.Pass, high is { } beat
          ? $"Your hand takes about {about}: not enough to beat {TableView.BidText(beat.Bid)}. Pass."
          : $"Your hand takes about {about}: too few to bid. Pass."),
      _ when view.IsDealer => (numbers[0], $"Your hand takes about {about} with {CardText.Symbol(trump)} as trump: bid {(int)numbers[0]}, the least that wins."),
      _ => ((Bid)Math.Min(about, HandScore.TricksPerHand), $"Your hand takes about {about} with {CardText.Symbol(trump)} as trump: bid {Math.Min(about, HandScore.TricksPerHand)}."),
    };
    return new(CoachTip.YourBid, "YOUR BID", text)
    {
      Note = "HOSS: you play alone and need all 6 tricks, +12 or −12.",
      OnMove = true,
      Focus = new() { Bid = bid },
    };
  }

  private static string First(List<Bid> numbers, IReadOnlyList<Bid> legal) => numbers.Count > 0 ? ((int)numbers[0]).ToString() : TableView.BidText(legal[0]);

  private static CoachLine Hoss(TableView view, int lone)
  {
    var mine = lone == view.MySeat;
    var points = view.Game.WinningBid?.Bid == Bid.DoubleHoss ? 24 : 12;
    var name = view.NameOf(lone);
    return new(CoachTip.Hoss, "GOING HOSS", mine
      ? "You went Hoss: you play alone and need all 6 tricks."
      : $"{name} went Hoss: alone, partner sitting out, needing all 6 tricks.")
    {
      Note = $"+{points} for all 6, −{points} at the first trick lost.",
      Focus = new() { Seat = lone },
    };
  }

  private static CoachLine NameTrump(TableView view)
  {
    var best = HandStrength.Best(view.Hand, HandStrength.Tricks);
    return new(CoachTip.Trump, "NAME TRUMP", $"You won the bid, so you name trump. {best} is your strongest.")
    {
      Note = "Tap it, then CONFIRM.",
      OnMove = true,
      Focus = new() { Suit = best, Cards = view.Hand.Where(c => Trumps.IsTrump(c, best)).ToHashSet() },
    };
  }

  private static CoachLine TrumpLadder(TableView view, Suit trump) =>
    new(CoachTip.Ladder, $"TRUMP IS {trump.ToString().ToUpperInvariant()} {CardText.Symbol(trump)}",
      "Trump beats every other suit. Its two jacks, the bars, are on top.")
    {
      Ladder = CoachLadder.Trump,
      Focus = new() { Cards = view.Hand.Where(c => Trumps.IsTrump(c, trump)).ToHashSet() },
    };

  private static CoachLine OtherSuits(Suit trump) =>
    new(CoachTip.OtherSuits, "THE OTHER SUITS",
      $"Other suits run A down to 9. {Trumps.SameColour(trump)} lost its jack: it's trump now.")
    {
      Note = "Only the suit led can win, if nobody plays trump.",
      Ladder = CoachLadder.OtherSuits,
    };

  private static CoachLine Lead(TableView view, Suit trump)
  {
    var cards = view.Playable;
    var ourBid = view.Game.WinningBid is { } won && view.IsUs(won.Seat);
    var topTrump = cards.Where(c => Trumps.IsTrump(c, trump)).OrderByDescending(c => Trumps.Strength(c, trump)).FirstOrDefault();
    var ace = cards.Where(c => !Trumps.IsTrump(c, trump) && c.Rank == Rank.Ace).FirstOrDefault();

    var (card, text) = (ourBid, topTrump, ace) switch
    {
      (true, { } t, _) => (t, $"You lead. Your team bid: lead {Short(t)}, your top trump, to draw theirs."),
      (_, _, { } a) => (a, $"You lead. Try {Short(a)}: an ace often takes the trick."),
      _ => (Lowest(cards, trump, led: null), $"You lead. Nothing sure to win: lead your lowest, {Short(Lowest(cards, trump, led: null))}."),
    };
    return new(CoachTip.Lead, "YOUR LEAD", text) { OnMove = true, Focus = new() { Cards = new HashSet<Card> { card } } };
  }

  private static CoachLine Follow(TableView view, Suit led, Suit trump)
  {
    var symbol = CardText.Symbol(led);
    var plays = view.CurrentPlays.Select(p => p.Card).ToList();
    var partner = view.SeatAt(SeatPosition.Top);
    var partnerWins = view.Game.WinningSeat == partner;   // the server says who is winning the trick so far
    var cards = view.Playable;
    var start = view.MustFollow ? $"{symbol} was led, so play a {symbol}." : $"No {symbol}? Play anything.";

    Card card;
    string advice;
    if (partnerWins)
    {
      card = Lowest(cards, trump, led);
      advice = $"{view.NameOf(partner)} is winning: play low, {Short(card)}.";
    }
    else if (cards.Where(c => Trumps.WinningPlay([.. plays, c], trump) == plays.Count).ToList() is { Count: > 0 } winners)
    {
      card = Lowest(winners, trump, led);
      advice = view.MustFollow || !Trumps.IsTrump(card, trump) ? $"{Short(card)} can take it." : $"Trump it with {Short(card)}.";
    }
    else
    {
      card = Lowest(cards, trump, led);
      advice = $"You can't take it: play low, {Short(card)}.";
    }
    return new(CoachTip.Follow, "FOLLOW SUIT", $"{start} {advice}") { OnMove = true, Focus = new() { Cards = new HashSet<Card> { card } } };
  }

  private static CoachLine Scoring(TableView view, (Team Bidders, Bid Bid, int Tricks, int Points) hand)
  {
    var ours = hand.Bidders == view.Us;
    var points = hand.Points >= 0 ? $"+{hand.Points}" : $"−{-hand.Points}";
    return new(CoachTip.Scoring, "SCORING",
      $"{(ours ? "Your" : "Their")} team bid {TableView.BidText(hand.Bid)} and took {hand.Tricks}: {points}. Only the bidders score.")
    {
      Note = "Set: minus the bid. First team to 31 wins.",
      Last = true,
    };
  }

  /// <summary>The weakest card for this trick: a card that cannot win first, then the lowest rank.</summary>
  private static Card Lowest(IEnumerable<Card> cards, Suit trump, Suit? led) =>
    cards.OrderBy(c => Trumps.Strength(c, trump, led)).ThenBy(c => Trumps.Strength(c, trump)).First();

  private static string Short(Card card) => CardText.Short(card);
}
