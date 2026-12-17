using Hoss.Domain;

namespace Hoss.Features.GetGame;

/// <summary>
/// The server's advice for the viewer's own move (docs/decisions/0010-server-sends-results.md, phase 3): what the Hard bot
/// would do with the viewer's cards and what is public, and why, as a <see cref="AdviceReason"/>. Never a sentence: the
/// app words the reason. Sent only when asked (<c>?advice=true</c>, Guided mode or LEARN TO PLAY), only in the seat's
/// own view, only on its move; never in the push. Advice, never a promise: any legal move still plays.
/// </summary>
public sealed record Advice(AdviceReason Reason)
{
  /// <summary>On a bid: the bid to make.</summary>
  public Bid? Bid { get; init; }

  /// <summary>Naming trump: the suit to name. On a bid: the suit of the estimate (<see cref="Tricks"/>).</summary>
  public Suit? Trump { get; init; }

  /// <summary>On a bid: about how many of the six tricks the viewer's side takes with <see cref="Trump"/> as trump.</summary>
  public int? Tricks { get; init; }

  /// <summary>In play: the card to play. Giving: the card to give the lone player.</summary>
  public Card? Card { get; init; }

  /// <summary>The Hoss exchange: what to ask the partner for (<see cref="PartnerCardRequest.Skip"/>: keep the hand).</summary>
  public PartnerCardRequest? Ask { get; init; }

  /// <summary>The Hoss exchange: the suit asked for, with <see cref="PartnerCardRequest.BestOf"/>.</summary>
  public Suit? AskSuit { get; init; }

  /// <summary>The Hoss exchange: the card to give up for the partner's.</summary>
  public Card? Discard { get; init; }

  /// <summary>In play, with the partner winning the trick: the legal cards that would take it from them (Guided mode's tag).</summary>
  public IReadOnlyList<Card> BeatsPartner { get; init; } = [];

  /// <summary>
  /// With <see cref="AdviceReason.OvertakePartner"/>: the first opponent to play after the viewer, the reason to take the
  /// trick from a winning partner.
  /// </summary>
  public Seat? NextOpponent { get; init; }
}

/// <summary>Why the advice is what it is: the app words each one. Only append new members.</summary>
public enum AdviceReason
{
  /// <summary>A bid: everyone else passed, so the dealer must bid.</summary>
  MustBid,

  /// <summary>A pass: someone on the other team went Hoss.</summary>
  TheyWentHoss,

  /// <summary>A pass: the partner holds the high bid.</summary>
  PartnerHasTheBid,

  /// <summary>A pass: the hand is too weak to bid (or to beat the high bid).</summary>
  TooWeak,

  /// <summary>A bid: the dealer's least winning bid.</summary>
  LeastThatWins,

  /// <summary>A bid: what the side should make with <see cref="Advice.Trump"/> as trump.</summary>
  WhatYouCanMake,

  /// <summary>A bid: go Hoss, alone for all six.</summary>
  GoHoss,

  /// <summary>A bid: go Double Hoss over a Hoss.</summary>
  GoDoubleHoss,

  /// <summary>Naming trump: the suit that scores best for the bid won.</summary>
  StrongestSuit,

  /// <summary>Naming trump on a Hoss: the suit most likely to take all six.</summary>
  BestForHoss,

  /// <summary>The Hoss exchange: keep the six dealt.</summary>
  KeepYourHand,

  /// <summary>The Hoss exchange: ask for the partner's best trump.</summary>
  AskBestTrump,

  /// <summary>The Hoss exchange: ask for the partner's best card.</summary>
  AskBestCard,

  /// <summary>The Hoss exchange: ask for the partner's best of a side suit.</summary>
  AskSuit,

  /// <summary>Giving: the best card of what was asked.</summary>
  BestOfAsked,

  /// <summary>Giving: none of what was asked, so the best card.</summary>
  NoneOfAsked,

  /// <summary>In play: the only legal card.</summary>
  OnlyCard,

  /// <summary>Leading a trump for the bidding side, to draw the other side's trumps.</summary>
  DrawTrumps,

  /// <summary>Leading a trump.</summary>
  LeadTrump,

  /// <summary>Leading the best card left in its suit.</summary>
  LeadBoss,

  /// <summary>Leading a card that is not sure to win.</summary>
  LeadLow,

  /// <summary>Following suit with a card that takes the trick so far.</summary>
  TakeIt,

  /// <summary>Out of the suit led: a trump that takes the trick so far.</summary>
  TrumpIt,

  /// <summary>The partner is winning the trick: a card that leaves it to them.</summary>
  PartnerWinning,

  /// <summary>Nothing legal takes the trick: a card to throw.</summary>
  CantWin,

  /// <summary>
  /// The partner is winning the trick, but an opponent still plays after the viewer (<see cref="Advice.NextOpponent"/>):
  /// a card that takes it from the partner, to keep it for the team.
  /// </summary>
  OvertakePartner,
}
