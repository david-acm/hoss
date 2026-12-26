using Hoss.Domain;
using Hoss.Domain.Bots;

namespace Hoss.Features.GetGame;

/// <summary>
/// Advice for one seat's own move (docs/decisions/0010-server-sends-results.md, phase 3): the move a bot of
/// <paramref name="level"/> would make (Hard, or Medium when Hard runs out of time), and why, as an
/// <see cref="AdviceReason"/> read off the move and the table. It decides from the seat's <see cref="BotView"/> only, so it
/// sees the seat's own cards and what is public, never another hand. Pure: <c>rng</c> is the only randomness.
/// </summary>
public static class Advisor
{
  /// <summary>The advice for <paramref name="view"/>'s decision, or null when there is nothing to advise (a deal).</summary>
  public static Advice? For(BotView view, BotLevel level, Random rng) => view.Decision switch
  {
    BotDecision.Bid => Bid(view, level, rng),
    BotDecision.Deal => null,
    _ => From(view, BotBrain.Decide(view, level, rng)),
  };

  private static Advice Bid(BotView view, BotLevel level, Random rng)
  {
    var (bid, trump, tricks) = level == BotLevel.Hard
      ? HardBot.BidWithEstimate(view, rng)
      : Medium(view, rng);
    return new Advice(Why(view, new BotMove.Bid(bid))) { Bid = bid, Trump = trump, Tricks = (int)Math.Round(tricks, MidpointRounding.AwayFromZero) };
  }

  private static (Bid, Suit, double) Medium(BotView view, Random rng)
  {
    var bid = ((BotMove.Bid)MediumBot.Decide(view, rng)).Value;
    var trump = HandStrength.Best(view.Hand, HandStrength.Tricks);
    return (bid, trump, HandStrength.Tricks(view.Hand, trump));
  }

  /// <summary>The advice for <paramref name="move"/>, the move chosen for <paramref name="view"/>, with its reason.</summary>
  internal static Advice Explain(BotView view, BotMove move) => From(view, move);

  private static Advice From(BotView view, BotMove move) => move switch
  {
    BotMove.NameTrump(var trump) => new Advice(Why(view, move)) { Trump = trump },
    BotMove.AskPartner ask => new Advice(Why(view, move)) { Ask = ask.Request, AskSuit = ask.Suit, Discard = ask.Discard },
    BotMove.GiveCard(var card) => new Advice(Why(view, move)) { Card = card },
    BotMove.Play(var card) when Why(view, move) is var reason => new Advice(reason)
    {
      Card = card,
      BeatsPartner = BeatsPartner(view),
      NextOpponent = reason == AdviceReason.OvertakePartner ? NextOpponent(view) : null,
    },
    _ => throw new ArgumentOutOfRangeException(nameof(move), move, "No advice for this move."),
  };

  /// <summary>Why <paramref name="move"/> is the move for <paramref name="view"/>: read off the move and the table.</summary>
  internal static AdviceReason Why(BotView view, BotMove move) => move switch
  {
    BotMove.Bid(var bid) => BidReason(view, bid),
    BotMove.NameTrump => view.WinningBid is { Bid: >= Domain.Bid.Hoss } ? AdviceReason.BestForHoss : AdviceReason.StrongestSuit,
    BotMove.AskPartner ask => AskReason(ask, view.Trump!.Value),
    BotMove.GiveCard => GiveReason(view),
    BotMove.Play(var card) => PlayReason(view, card),
    _ => throw new ArgumentOutOfRangeException(nameof(move), move, "No advice for this move."),
  };

  private static AdviceReason BidReason(BotView view, Bid bid)
  {
    var legal = view.LegalBids;
    var high = view.Bids.Where(b => b.Bid != Domain.Bid.Pass).MaxBy(b => b.Bid);
    var least = legal.Where(b => b is >= Domain.Bid.One and <= Domain.Bid.Six).Cast<Bid?>().FirstOrDefault();
    return bid switch
    {
      _ when !legal.Contains(Domain.Bid.Pass) => AdviceReason.MustBid,
      Domain.Bid.Hoss => AdviceReason.GoHoss,
      Domain.Bid.DoubleHoss => AdviceReason.GoDoubleHoss,
      Domain.Bid.Pass when view.PartnerHasTheDoubleHoss => AdviceReason.PartnerHasTheBid,
      Domain.Bid.Pass when high is { Bid: Domain.Bid.Hoss or Domain.Bid.DoubleHoss } => AdviceReason.TheyWentHoss,
      Domain.Bid.Pass when high is { } h && h.Seat == Partner(view.Seat) => AdviceReason.PartnerHasTheBid,
      Domain.Bid.Pass => AdviceReason.TooWeak,
      _ when view.Seat == view.Dealer && bid == least => AdviceReason.LeastThatWins,
      _ => AdviceReason.WhatYouCanMake,
    };
  }

  private static AdviceReason AskReason(BotMove.AskPartner ask, Suit trump) => ask switch
  {
    { Request: PartnerCardRequest.Skip } => AdviceReason.KeepYourHand,
    { Request: PartnerCardRequest.BestCard } => AdviceReason.AskBestCard,
    { Suit: { } suit } when suit == trump => AdviceReason.AskBestTrump,
    _ => AdviceReason.AskSuit,
  };

  private static AdviceReason GiveReason(BotView view) =>
    view.PartnerAsk is { Request: PartnerCardRequest.BestOf, Suit: { } asked } && view.Trump is { } trump
      && view.Hand.All(c => Trumps.EffectiveSuit(c, trump) != asked)
      ? AdviceReason.NoneOfAsked
      : AdviceReason.BestOfAsked;

  /// <summary>With the partner winning the trick, the legal cards that would take it from them.</summary>
  private static IReadOnlyList<Card> BeatsPartner(BotView view)
  {
    var trump = view.Trump!.Value;
    var trick = view.Trick!;
    var plays = trick.Plays.Select(p => p.Card).ToList();
    return PartnerWins(view)
      ? [.. view.LegalPlays.Where(c => Wins(plays, c, trump))]
      : [];
  }

  private static bool PartnerWins(BotView view)
  {
    var plays = view.Trick!.Plays;
    return plays.Count > 0 && plays[Trumps.WinningPlay([.. plays.Select(p => p.Card)], view.Trump!.Value)].Seat == Partner(view.Seat);
  }

  private static AdviceReason PlayReason(BotView view, Card card)
  {
    var trump = view.Trump!.Value;
    var plays = view.Trick!.Plays.Select(p => p.Card).ToList();
    if (view.LegalPlays.Count == 1)
      return AdviceReason.OnlyCard;

    if (plays.Count == 0)
      return Trumps.IsTrump(card, trump)
        ? view.WinningBid?.Seat.Team == view.Team ? AdviceReason.DrawTrumps : AdviceReason.LeadTrump
        : IsBoss(view, card, trump) ? AdviceReason.LeadBoss : AdviceReason.LeadLow;

    if (Wins(plays, card, trump))
      return PartnerWins(view) && NextOpponent(view) is not null ? AdviceReason.OvertakePartner
        : Trumps.EffectiveSuit(card, trump) == Trumps.EffectiveSuit(plays[0], trump) ? AdviceReason.TakeIt
        : AdviceReason.TrumpIt;
    return PartnerWins(view) ? AdviceReason.PartnerWinning : AdviceReason.CantWin;
  }

  /// <summary>The first opponent to play to the trick after this seat, in play order; null when none is left to play.</summary>
  private static Seat? NextOpponent(BotView view)
  {
    var trick = view.Trick!;
    var seat = view.Seat;
    for (var left = trick.Active.Count - trick.Plays.Count - 1; left > 0; left--)
    {
      seat = trick.Active.After(seat);
      if (seat.Team != view.Team)
        return seat;
    }

    return null;
  }

  private static bool Wins(List<Card> plays, Card card, Suit trump) => Trumps.WinningPlay([.. plays, card], trump) == plays.Count;

  /// <summary>No card of its suit that this seat cannot see (not in its hand, not played face up) is stronger.</summary>
  private static bool IsBoss(BotView view, Card card, Suit trump)
  {
    var suit = Trumps.EffectiveSuit(card, trump);
    var seen = view.Hand.Concat(view.TricksTaken.SelectMany(t => t.Plays).Select(p => p.Card)).ToHashSet();
    return Deck.All.Where(c => !seen.Contains(c) && Trumps.EffectiveSuit(c, trump) == suit)
      .All(c => Trumps.Strength(c, trump, suit) < Trumps.Strength(card, trump, suit));
  }

  private static Seat Partner(Seat seat) => new((seat.Number + 2) % Seat.Count);
}
