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
/// every line is worded from what happened, and each suggestion (the bid, the trump, the card) is the server's advice
/// (<see cref="TableView.Advice"/>: the Hard bot's move and a reason code, which <see cref="AdviceWords"/> words; the page
/// asks for it during the lesson). Without advice a step still explains the moment, with nothing pointed at.
/// Suggestions are advice, never a promise. Pure.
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
      CoachTip.Lead when view.IsMyTurn && view.CurrentPlays.Count == 0 && view.Trump is not null => Lead(view),
      CoachTip.Follow when view.IsMyTurn && view.Led is { } led && view.Trump is not null => Follow(view, led),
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

  private static CoachLine YourBid(TableView view) =>
    new(CoachTip.YourBid, "YOUR BID", view.Advice is { Bid: not null } advice
      ? AdviceWords.Bid(advice, view)
      : "Bid how many of the 6 tricks your team will take, or pass.")
    {
      Note = "HOSS: you play alone and need all 6 tricks, +12 or −12.",
      OnMove = true,
      Focus = view.Advice is { Bid: { } bid } ? new() { Bid = bid } : null,
    };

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

  private static CoachLine NameTrump(TableView view) =>
    new(CoachTip.Trump, "NAME TRUMP", view.Advice is { Trump: not null } advice
      ? AdviceWords.Trump(advice)
      : "You won the bid, so you name trump.")
    {
      Note = "Tap it, then CONFIRM.",
      OnMove = true,
      Focus = view.Advice is { Trump: { } best }
        ? new() { Suit = best, Cards = view.Hand.Where(c => Trumps.IsTrump(c, best)).ToHashSet() }
        : null,
    };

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

  private static CoachLine Lead(TableView view) =>
    new(CoachTip.Lead, "YOUR LEAD", view.Advice is { Card: not null } advice ? AdviceWords.Lead(advice) : "You lead: any card you hold.")
    {
      OnMove = true,
      Focus = Suggested(view),
    };

  private static CoachLine Follow(TableView view, Suit led)
  {
    var symbol = CardText.Symbol(led);
    var start = view.MustFollow ? $"{symbol} was led, so play a {symbol}." : $"No {symbol}? Play anything.";
    return new(CoachTip.Follow, "FOLLOW SUIT", view.Advice is { Card: not null } advice ? $"{start} {AdviceWords.Follow(advice, view)}" : start)
    {
      OnMove = true,
      Focus = Suggested(view),
    };
  }

  /// <summary>The card the server's advice suggests, glowing; none without advice.</summary>
  private static CoachFocus? Suggested(TableView view) =>
    view.Advice is { Card: { } card } ? new() { Cards = new HashSet<Card> { card } } : null;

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

}
