namespace Hoss.Domain.Bots;

/// <summary>
/// The Medium strategy: a sensible human. It bids what its hand should take (<see cref="HandStrength"/>),
/// names the suit that estimate was for, goes alone only with a hand that can hardly lose a trick, draws
/// trumps when its side has the bid, leaves a winning partner alone, wins cheaply and throws low.
/// Deterministic: it never uses the random source. It decides from its <see cref="BotView"/> only and picks
/// among the view's legal options (<see cref="BotView.LegalBids"/>, <see cref="BotView.LegalPlays"/>).
/// </summary>
public static class MediumBot
{
  /// <summary>What the partner should add to its tricks: unknown yet, passed, or bid (Hard reads others' bids by them too).</summary>
  internal const double PartnerUnknown = 0.8;
  internal const double PartnerPassed = 0.5;
  internal const double PartnerBid = 1.0;

  public static BotMove Decide(BotView view, Random rng) => view.Decision switch
  {
    BotDecision.Deal => new BotMove.Deal(),
    BotDecision.Bid => new BotMove.Bid(Bid(view)),
    BotDecision.NameTrump => new BotMove.NameTrump(NameTrump(view)),
    BotDecision.AskPartner => Ask(view),
    BotDecision.GiveCard => new BotMove.GiveCard(Give(view)),
    BotDecision.Play => new BotMove.Play(Play(view)),
    _ => throw new ArgumentOutOfRangeException(nameof(view), view.Decision, "No move for this decision."),
  };

  // ── Bidding ─────────────────────────────────────────────────────────────────────────────────────────

  private static Bid Bid(BotView view)
  {
    var legal = view.LegalBids;
    if (view.PartnerHasTheDoubleHoss)       // calling it too would take it from its partner
      return Domain.Bid.Pass;
    var lone = LoneStrength(view.Hand);
    if (legal.Contains(Domain.Bid.DoubleHoss))
      return lone.Losers == 0 || (lone.Losers == 1 && lone.Trumps >= 5) ? Domain.Bid.DoubleHoss : Choose(legal, Domain.Bid.Pass);
    if (legal.Contains(Domain.Bid.Hoss) && (lone.Losers == 0 || (lone.Losers == 1 && lone.Trumps >= 4)))
      return Domain.Bid.Hoss;

    var highest = view.Bids.Where(b => b.Bid != Domain.Bid.Pass).MaxBy(b => b.Bid);
    var partner = Partner(view.Seat);
    var expected = Math.Min(HandScore.TricksPerHand, (int)Math.Floor(Best(view.Hand).Tricks + PartnerShare(view, partner)));
    var numbers = legal.Where(b => b is >= Domain.Bid.One and <= Domain.Bid.Six).ToList();

    if (!legal.Contains(Domain.Bid.Pass))   // stuck: the least it may bid
      return numbers.Count > 0 ? numbers[0] : legal[0];
    if (highest?.Seat == partner)           // its partner holds the bid: don't fight over it
      return Domain.Bid.Pass;
    if (numbers.Count == 0 || (int)numbers[0] > expected)
      return Domain.Bid.Pass;

    // The dealer bids last: the least that wins is enough (a made bid scores the tricks taken anyway).
    return view.Seat == view.Dealer ? numbers[0] : (Bid)expected;
  }

  private static double PartnerShare(BotView view, Seat partner) =>
    view.Bids.FirstOrDefault(b => b.Seat == partner) switch
    {
      null => PartnerUnknown,
      { Bid: Domain.Bid.Pass } => PartnerPassed,
      _ => PartnerBid,
    };

  private static Bid Choose(IReadOnlyList<Bid> legal, Bid preferred) => legal.Contains(preferred) ? preferred : legal[0];

  // ── Trump ───────────────────────────────────────────────────────────────────────────────────────────

  /// <summary>The suit its bid was reckoned for: fewest losers when it plays alone, most tricks otherwise.</summary>
  private static Suit NameTrump(BotView view) =>
    view.WinningBid is { Bid: >= Domain.Bid.Hoss } ? LoneStrength(view.Hand).Trump : Best(view.Hand).Trump;

  private static (Suit Trump, double Tricks) Best(IReadOnlyList<Card> hand)
  {
    var trump = HandStrength.Best(hand, HandStrength.Tricks);
    return (trump, HandStrength.Tricks(hand, trump));
  }

  private static (Suit Trump, int Losers, int Trumps) LoneStrength(IReadOnlyList<Card> hand)
  {
    var trump = HandStrength.Best(hand, (cards, suit) => -HandStrength.Losers(cards, suit) + HandStrength.Tricks(cards, suit) / 100);
    return (trump, HandStrength.Losers(hand, trump), hand.Count(c => Trumps.IsTrump(c, trump)));
  }

  // ── Hoss exchange ───────────────────────────────────────────────────────────────────────────────────

  /// <summary>Skip with a hand that cannot lose; otherwise ask for a trump when its trumps can lose, else the best card, discarding its weakest.</summary>
  private static BotMove.AskPartner Ask(BotView view)
  {
    var trump = view.Trump!.Value;
    if (HandStrength.Losers(view.Hand, trump) == 0)
      return new(PartnerCardRequest.Skip, null, null);

    var discard = view.Hand
      .OrderBy(c => Trumps.Strength(c, trump))
      .ThenBy(c => view.Hand.Count(o => Trumps.EffectiveSuit(o, trump) == Trumps.EffectiveSuit(c, trump)))   // empty a short suit
      .First();
    return HandStrength.TrumpLosers(view.Hand, trump) > 0 || view.Hand.Count(c => Trumps.IsTrump(c, trump)) < 3
      ? new(PartnerCardRequest.BestOf, trump, discard)
      : new(PartnerCardRequest.BestCard, null, discard);
  }

  /// <summary>The strongest card of the asked suit (effective suit), or its strongest card.</summary>
  private static Card Give(BotView view)
  {
    var trump = view.Trump!.Value;
    var asked = view.PartnerAsk is { Request: PartnerCardRequest.BestOf, Suit: { } suit }
      ? view.Hand.Where(c => Trumps.EffectiveSuit(c, trump) == suit).ToList()
      : [];
    return (asked.Count > 0 ? asked : view.Hand).MaxBy(c => Trumps.Strength(c, trump))!;
  }

  // ── Play ────────────────────────────────────────────────────────────────────────────────────────────

  private static Card Play(BotView view)
  {
    var trump = view.Trump!.Value;
    var trick = view.Trick!;
    var legal = view.LegalPlays;
    if (trick.Led is not { } ledCard)
      return Lead(view, trump);

    var led = Trumps.EffectiveSuit(ledCard, trump);
    var winning = trick.Plays[Trumps.WinningPlay([.. trick.Plays.Select(p => p.Card)], trump)];
    if (winning.Seat == Partner(view.Seat))
      return Lowest(legal, trump, led);

    var winners = legal.Where(c => Trumps.Strength(c, trump, led) > Trumps.Strength(winning.Card, trump, led)).ToList();
    return winners.Count > 0 ? winners.MinBy(c => Trumps.Strength(c, trump, led))! : Lowest(legal, trump, led);
  }

  /// <summary>
  /// Its side has the bid: lead its top trump while it is the best one left and the others still hold trumps.
  /// Otherwise cash a side card nobody can beat, else lead its lowest card.
  /// </summary>
  private static Card Lead(BotView view, Suit trump)
  {
    var unseen = Unseen(view);
    bool IsBoss(Card card) => !unseen.Any(u =>
      Trumps.EffectiveSuit(u, trump) == Trumps.EffectiveSuit(card, trump) && Trumps.Strength(u, trump) > Trumps.Strength(card, trump));

    var topTrump = view.Hand.Where(c => Trumps.IsTrump(c, trump)).MaxBy(c => Trumps.Strength(c, trump));
    var ourBid = view.WinningBid?.Seat.Team == view.Team;
    if (ourBid && topTrump is not null && unseen.Any(c => Trumps.IsTrump(c, trump)) && IsBoss(topTrump))
      return topTrump;

    var sideBoss = view.Hand.Where(c => !Trumps.IsTrump(c, trump) && IsBoss(c)).MaxBy(c => c.Rank);
    return sideBoss ?? Lowest(view.Hand, trump, led: null);
  }

  /// <summary>The cheapest card to give up: the weakest for this trick, a side card before a trump, the lowest rank.</summary>
  private static Card Lowest(IReadOnlyList<Card> cards, Suit trump, Suit? led) =>
    cards.OrderBy(c => Trumps.Strength(c, trump, led)).ThenBy(c => Trumps.Strength(c, trump)).First();

  /// <summary>Cards it has not seen: not in its hand and not played this hand.</summary>
  private static HashSet<Card> Unseen(BotView view)
  {
    var seen = view.TricksTaken.SelectMany(t => t.Plays).Concat(view.Trick?.Plays ?? []).Select(p => p.Card);
    return [.. Deck.All.Except(view.Hand).Except(seen)];
  }

  private static Seat Partner(Seat seat) => new((seat.Number + 2) % Seat.Count);
}
