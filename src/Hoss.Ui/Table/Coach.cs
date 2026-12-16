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
/// rules: <see cref="HandStrength"/>, <see cref="BidRules"/> through <see cref="TableView.LegalBids"/>, and
/// <see cref="Trumps"/>. Suggestions are advice, never a promise. Pure.
/// </summary>
public static class Coach
{
  public static int Steps { get; } = Enum.GetValues<CoachTip>().Length;

  public static CoachLine? Next(TableView view, IReadOnlySet<CoachTip> seen) => throw new NotImplementedException();

  public static bool Fits(CoachTip tip, TableView view, IReadOnlySet<CoachTip> seen) => throw new NotImplementedException();
}
