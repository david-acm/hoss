namespace Hoss.Domain.Bots;

/// <summary>
/// The Hard strategy: a strong player who counts cards. Where <see cref="MediumBot"/> follows rules of thumb, Hard looks
/// ahead: for each choice it guesses, many times over, where the cards it cannot see lie (<see cref="Guess"/>: consistent
/// with the card counts, the cards already played and the suits each seat has shown it is out of) and plays the rest of
/// the hand out quickly (<see cref="Playout"/>), then takes the choice that scored best on average.
/// <list type="bullet">
/// <item>Bidding: for each suit as trump it estimates how many tricks its side takes and how often a lone hand (with the
/// partner's best trump) takes all six, over guessed deals that fit the bids made so far (<see cref="Auction"/>: an
/// opponent's bid means a strong hand there, a pass a weaker one); it bids the least that wins as the dealer, otherwise
/// the highest it is three times in four sure to make, goes Hoss or Double Hoss when that pays better (never over its
/// partner's), and passes when even the least bid would lose points on average.</item>
/// <item>Trump: the suit that scores best for the bid it won.</item>
/// <item>The Hoss exchange: the ask and discard that most often take all six tricks over guessed deals that fit the
/// auction; giving, it gives as Medium does (the best card of what was asked), which is what a lone player counts
/// on.</item>
/// <item>Play: the legal card that scores best over the guessed deals, counting the cards played and each seat's
/// voids.</item>
/// </list>
/// It sees only its <see cref="BotView"/> and chooses only among its legal options. Deterministic for a given random
/// source, which is its only randomness (the guesses).
/// </summary>
public static class HardBot
{
  // A card's guesses are cheap (none has to fit the auction), and more of them win more games (docs/decisions/0003-bots.md);
  // more for a bid or the exchange did not.
  private const int PlaySamples = 180;
  private const int BidSamples = 60;
  private const int ExchangeSamples = 40;

  // The two bidding thresholds trade wins against sets (BotStrengthShould measures both): a made bid scores the tricks
  // taken whatever was bid, so bidding higher than needed only shuts the others out, and every set costs the bid. Bolder
  // settings (-0.5 and 0.6) won a few more games against Medium but were set on a quarter of the bids they won.

  /// <summary>Bid a number only when even the least one is worth at least this much on average (a set costs the bid).</summary>
  private const double WorthBidding = 0;

  /// <summary>Bid higher than needed (to shut the others out) only while this sure to make it.</summary>
  private const double SureToMake = 0.75;

  public static BotMove Decide(BotView view, Random rng) => view.Decision switch
  {
    BotDecision.Deal => new BotMove.Deal(),
    BotDecision.Bid => new BotMove.Bid(Bid(view, rng)),
    BotDecision.NameTrump => new BotMove.NameTrump(NameTrump(view, rng)),
    BotDecision.AskPartner => Ask(view, rng),
    BotDecision.GiveCard => MediumBot.Decide(view, rng),   // the best card of what was asked: what the lone player counts on
    BotDecision.Play => new BotMove.Play(Play(view, rng)),
    _ => throw new ArgumentOutOfRangeException(nameof(view), view.Decision, "No move for this decision."),
  };

  // ── Bidding ─────────────────────────────────────────────────────────────────────────────────────────

  private static Bid Bid(BotView view, Random rng) => Bid(view, Outlooks(view, rng));

  /// <summary>
  /// The bid Hard makes and the estimate it rests on, for advice (<see cref="Advisor"/>): the suit its side does best
  /// with and about how many tricks it takes then. The same guesses as <see cref="Decide"/>, so the same bid.
  /// </summary>
  public static (Bid Bid, Suit Trump, double Tricks) BidWithEstimate(BotView view, Random rng)
  {
    var outlook = Outlooks(view, rng);
    var best = outlook.MaxBy(o => o.Expected)!;
    return (Bid(view, outlook), best.Trump, best.Expected);
  }

  private static Bid Bid(BotView view, List<Outlook> outlook)
  {
    var legal = view.LegalBids;
    if (view.PartnerGoesAlone)   // a Double Hoss would take it from its partner
      return Domain.Bid.Pass;
    var lone = outlook.Max(o => o.AllSix);

    if (legal.Contains(Domain.Bid.DoubleHoss))
      return lone >= 0.5 ? Domain.Bid.DoubleHoss : legal[0];

    var numbers = legal.Where(b => b is >= Domain.Bid.One and <= Domain.Bid.Six).ToList();
    var best = numbers.Count == 0 ? double.NegativeInfinity : numbers.Max(b => outlook.Max(o => o.Worth((int)b)));
    if (legal.Contains(Domain.Bid.Hoss) && HandScore.HossBid * (2 * lone - 1) > Math.Max(best, 2))
      return Domain.Bid.Hoss;

    if (!legal.Contains(Domain.Bid.Pass))   // stuck: the least it may bid
      return numbers.Count > 0 ? numbers[0] : legal[0];

    var highest = view.Bids.Where(b => b.Bid != Domain.Bid.Pass).MaxBy(b => b.Bid);
    if (highest?.Seat == Partner(view.Seat) || numbers.Count == 0)
      return Domain.Bid.Pass;

    var least = numbers[0];
    if (outlook.Max(o => o.Worth((int)least)) < WorthBidding)
      return Domain.Bid.Pass;
    if (view.Seat == view.Dealer)
      return least;

    var sure = numbers.Where(b => outlook.Max(o => o.Making((int)b)) >= SureToMake).ToList();
    return sure.Count > 0 ? sure[^1] : least;
  }

  /// <summary>Its outlook with each suit as trump, all from the same guessed deals.</summary>
  private static List<Outlook> Outlooks(BotView view, Random rng)
  {
    var deals = Deals(view, rng);
    return [.. Enum.GetValues<Suit>().Select(trump => Outlook.For(view.Seat, view.Hand, trump, deals))];
  }

  /// <summary>
  /// <see cref="BidSamples"/> guesses of the other 18 cards before any is played, each fitting the bids so far as well as
  /// <see cref="Auction.Deal"/> finds in a few tries.
  /// </summary>
  private static int[][] Deals(BotView view, Random rng)
  {
    var me = view.Seat.Number;
    var mine = CardBits.Mask(view.Hand);
    var auction = Auction.Read(view.Seat, view.Dealer, view.Bids);
    Span<int> need = stackalloc int[Seat.Count];
    for (var s = 0; s < Seat.Count; s++)
      need[s] = s == me ? 0 : view.Hand.Count;

    var deals = new int[BidSamples][];
    for (var sample = 0; sample < BidSamples; sample++)
    {
      deals[sample] = new int[Seat.Count];
      deals[sample][me] = mine;
      auction.Deal(deals[sample], CardBits.All & ~mine, need, rng);
    }
    return deals;
  }

  /// <summary>How a hand should do with one trump, over guessed deals of the other 18 cards; it leads the first trick.</summary>
  private sealed record Outlook(Suit Trump, double[] TricksAtLeast, double AllSix)
  {
    public static Outlook For(Seat seat, IReadOnlyList<Card> hand, Suit trump, int[][] deals)
    {
      var me = seat.Number;
      var mine = CardBits.Mask(hand);
      var atLeast = new double[HandScore.TricksPerHand + 1];
      var skipWins = 0;
      var askWins = 0;
      var skip = new Exchange.Option(PartnerCardRequest.Skip, null, -1);
      var askTrump = new Exchange.Option(PartnerCardRequest.BestOf, trump, Exchange.Weakest(trump, mine));
      foreach (var hands in deals)
      {
        var team = new Playout(trump, me, 1, Playout.NoSeat);
        team.Reset(hands, me, [], 0, 0);
        var tricks = team.PlayOutTricks();
        for (var t = 0; t <= tricks; t++)
          atLeast[t]++;

        skipWins += Exchange.TakesAllSix(trump, me, hands, skip) ? 1 : 0;
        askWins += Exchange.TakesAllSix(trump, me, hands, askTrump) ? 1 : 0;
      }

      for (var t = 0; t < atLeast.Length; t++)
        atLeast[t] /= deals.Length;
      return new(trump, atLeast, (double)Math.Max(skipWins, askWins) / deals.Length);
    }

    /// <summary>How many tricks its side takes on average.</summary>
    public double Expected => TricksAtLeast.Skip(1).Sum();

    /// <summary>How likely its side makes <paramref name="bid"/> tricks.</summary>
    public double Making(int bid) => TricksAtLeast[bid];

    /// <summary>The average points of bidding <paramref name="bid"/>: the tricks taken when made, −bid when set.</summary>
    public double Worth(int bid)
    {
      var made = 0.0;
      for (var t = bid; t <= HandScore.TricksPerHand; t++)
        made += t * (TricksAtLeast[t] - (t < HandScore.TricksPerHand ? TricksAtLeast[t + 1] : 0));
      return made - bid * (1 - TricksAtLeast[bid]);
    }
  }

  // ── Trump ───────────────────────────────────────────────────────────────────────────────────────────

  private static Suit NameTrump(BotView view, Random rng)
  {
    var outlook = Outlooks(view, rng);
    return view.WinningBid is { Bid: >= Domain.Bid.Hoss }
      ? outlook.MaxBy(o => o.AllSix)!.Trump
      : outlook.MaxBy(o => o.Worth((int)view.WinningBid!.Bid))!.Trump;
  }

  // ── Hoss exchange ───────────────────────────────────────────────────────────────────────────────────

  /// <summary>The ask and discard (or a skip) that most often takes all six, over guessed deals that fit the auction.</summary>
  private static BotMove.AskPartner Ask(BotView view, Random rng)
  {
    var trump = view.Trump!.Value;
    var me = view.Seat.Number;
    var mine = CardBits.Mask(view.Hand);
    var auction = Auction.Read(view.Seat, view.Dealer, view.Bids);
    var options = Exchange.Options(trump, mine);
    var wins = new int[options.Count];
    var hands = new int[Seat.Count];
    Span<int> need = stackalloc int[Seat.Count];
    for (var s = 0; s < Seat.Count; s++)
      need[s] = s == me ? 0 : view.Hand.Count;

    for (var sample = 0; sample < ExchangeSamples; sample++)
    {
      Array.Clear(hands);
      hands[me] = mine;
      auction.Deal(hands, CardBits.All & ~mine, need, rng);
      for (var i = 0; i < options.Count; i++)
        wins[i] += Exchange.TakesAllSix(trump, me, hands, options[i]) ? 1 : 0;
    }

    var best = options[Array.IndexOf(wins, wins.Max())];   // the first best: a skip, then the plainest ask
    return best.Request == PartnerCardRequest.Skip
      ? new(PartnerCardRequest.Skip, null, null)
      : new(best.Request, best.Suit, CardBits.Cards[best.Discard]);
  }

  // ── Play ────────────────────────────────────────────────────────────────────────────────────────────

  private static Card Play(BotView view, Random rng)
  {
    var legal = view.LegalPlays;
    if (legal.Count == 1)
      return legal[0];

    var trump = view.Trump!.Value;
    var table = TrumpTable.For(trump);
    var me = view.Seat.Number;
    var mine = CardBits.Mask(view.Hand);
    var trick = view.Trick!;
    var played = CardBits.Mask(view.TricksTaken.SelectMany(t => t.Plays).Concat(trick.Plays).Select(p => p.Card));
    var voids = Voids(view, table);
    var bidder = view.WinningBid!.Seat.Number;
    var bid = (int)view.WinningBid.Bid;
    var sittingOut = view.SittingOut?.Number ?? Playout.NoSeat;
    var bidderTricks = view.TricksTaken.Count(t => t.Winner.Team == view.WinningBid.Seat.Team);
    int[] trickCards = [.. trick.Plays.Select(p => CardBits.Index(p.Card))];

    Span<int> need = stackalloc int[Seat.Count];
    foreach (var seat in Seat.All)
      need[seat.Number] = seat.Number == me || seat.Number == sittingOut ? 0 : view.CardCounts.GetValueOrDefault(seat);

    var candidates = legal.OrderBy(c => table.Cost(CardBits.Index(c), trick.Led is { } led ? table.EffectiveSuit[CardBits.Index(led)] : -1)).ToList();
    var totals = new long[candidates.Count];
    var hands = new int[Seat.Count];
    var playout = new Playout(trump, bidder, bid, sittingOut);
    for (var sample = 0; sample < PlaySamples; sample++)
    {
      Array.Clear(hands);
      hands[me] = mine;
      Guess.Deal(hands, CardBits.All & ~mine & ~played, need, voids, table, rng);
      for (var i = 0; i < candidates.Count; i++)
      {
        playout.Reset(hands, trick.Leader.Number, trickCards, bidderTricks, view.TricksTaken.Count);
        totals[i] += playout.PlayOut(CardBits.Index(candidates[i]), me % 2);
      }
    }

    var best = 0;
    for (var i = 1; i < candidates.Count; i++)
      if (totals[i] > totals[best])
        best = i;
    return candidates[best];
  }

  /// <summary>Per seat, the effective suits it has shown it holds none of: it did not follow when they were led.</summary>
  private static int[] Voids(BotView view, TrumpTable table)
  {
    var voids = new int[Seat.Count];
    foreach (var plays in view.TricksTaken.Select(t => t.Plays).Append(view.Trick!.Plays))
    {
      if (plays.Count == 0)
        continue;
      var led = table.EffectiveSuit[CardBits.Index(plays[0].Card)];
      foreach (var play in plays.Skip(1).Where(p => table.EffectiveSuit[CardBits.Index(p.Card)] != led))
        voids[play.Seat.Number] |= 1 << led;
    }
    return voids;
  }

  private static Seat Partner(Seat seat) => new((seat.Number + 2) % Seat.Count);
}

/// <summary>The Hoss exchange as Hard reckons it: the lone player's options, and whether one takes all six on a known deal.</summary>
internal static class Exchange
{
  /// <summary>A skip, or a request with the card to discard.</summary>
  public sealed record Option(PartnerCardRequest Request, Suit? Suit, int Discard);

  /// <summary>A skip first, then "your best trump", "your best card" and the side suits, each with every discard.</summary>
  public static IReadOnlyList<Option> Options(Suit trump, int hand)
  {
    List<Option> options = [new(PartnerCardRequest.Skip, null, -1)];
    (PartnerCardRequest, Suit?)[] asks =
    [
      (PartnerCardRequest.BestOf, trump),
      (PartnerCardRequest.BestCard, null),
      .. Enum.GetValues<Suit>().Where(s => s != trump).Select(s => (PartnerCardRequest.BestOf, (Suit?)s)),
    ];
    foreach (var (request, suit) in asks)
      foreach (var discard in CardBits.Indices(hand))
        options.Add(new(request, suit, discard));
    return options;
  }

  /// <summary>
  /// Whether <paramref name="lone"/>, playing alone after <paramref name="option"/>, takes all six on this deal. The
  /// partner is assumed to give what was asked (its best card of that effective suit, else its best card), as the bots do.
  /// </summary>
  public static bool TakesAllSix(Suit trump, int lone, int[] hands, Option option)
  {
    var table = TrumpTable.For(trump);
    var partner = (lone + 2) % Seat.Count;
    Span<int> after = stackalloc int[Seat.Count];
    hands.CopyTo(after);
    if (option.Request != PartnerCardRequest.Skip)
    {
      var asked = option.Suit is { } suit ? hands[partner] & table.SuitMask[(int)suit] : 0;
      var given = Best(asked != 0 ? asked : hands[partner], table);
      after[lone] = (after[lone] & ~(1 << option.Discard)) | 1 << given;
    }
    after[partner] = 0;

    var playout = new Playout(trump, lone, HandScore.HossBid, partner);
    playout.Reset(after, lone, [], 0, 0);
    return playout.PlayOutTricks() == HandScore.TricksPerHand;
  }

  /// <summary>The card a lone player gives up first: its cheapest.</summary>
  public static int Weakest(Suit trump, int hand)
  {
    var table = TrumpTable.For(trump);
    return CardBits.Indices(hand).MinBy(c => table.Cost(c, -1));
  }

  private static int Best(int cards, TrumpTable table) =>
    CardBits.Indices(cards).MaxBy(c => table.Power[c]);
}
