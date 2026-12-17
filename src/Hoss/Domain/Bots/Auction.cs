namespace Hoss.Domain.Bots;

/// <summary>
/// What the bids so far say about the hands Hard cannot see, read the way a sensible player bids (<see cref="MediumBot"/>,
/// by <see cref="HandStrength"/>): a number means the seat reckoned its hand, plus a share for its partner, at least that
/// many tricks; a pass means it did not reckon it could beat the bid before it; a Hoss means a hand that can hardly lose
/// a trick. A bid that says nothing is not read: a dealer stuck with the bid, a pass behind its partner's bid (nobody
/// outbids a partner), a pass once no number is left. The guessing seat's own bids are not read either.
/// <para>
/// <see cref="Deal"/> guesses the hidden cards as <see cref="Guess"/> does, a few times over, and keeps the first deal that
/// fits every bid read, else the one that fits best: bounded, so a bid stays quick, and soft, since people bid by feel.
/// Public knowledge only (the bids are on the table), never another seat's cards.
/// </para>
/// </summary>
internal sealed class Auction
{
  /// <summary>Guesses tried for one deal before it settles for the best fit.</summary>
  public const int Tries = 40;

  /// <summary>How far, in tricks, a hand may be off its bid and still fit it: players bid by feel, not by the formula.</summary>
  public const double Slack = 0.25;

  /// <summary>The losers a hand that went Hoss can have (<see cref="HandStrength.Losers"/>).</summary>
  private const int HossLosers = 1;

  private readonly List<Reading> readings;

  private Auction(List<Reading> readings) => this.readings = readings;

  /// <summary>One bid read: its seat's hand should take at least <c>AtLeast</c> tricks, under <c>Below</c>, or go alone.</summary>
  private sealed record Reading(int Seat, double AtLeast, double Below, bool Alone);

  /// <summary>Nothing read: every deal fits.</summary>
  public bool SaysNothing => readings.Count == 0;

  /// <summary>Reads <paramref name="bids"/> (in bidding order) as seen from <paramref name="me"/>.</summary>
  public static Auction Read(Seat me, Seat dealer, IReadOnlyList<PlacedBid> bids)
  {
    var readings = new List<Reading>();
    for (var i = 0; i < bids.Count; i++)
    {
      var (seat, bid) = (bids[i].Seat, bids[i].Bid);
      if (seat == me)
        continue;

      var before = bids.Take(i).ToList();
      var highest = before.Where(b => b.Bid != Bid.Pass).MaxBy(b => b.Bid);
      var partner = new Seat((seat.Number + 2) % Seat.Count);
      var share = before.FirstOrDefault(b => b.Seat == partner) switch
      {
        null => MediumBot.PartnerUnknown,
        { Bid: Bid.Pass } => MediumBot.PartnerPassed,
        _ => MediumBot.PartnerBid,
      };

      if (bid is Bid.Hoss or Bid.DoubleHoss)
        readings.Add(new(seat.Number, double.NegativeInfinity, double.PositiveInfinity, Alone: true));
      else if (bid != Bid.Pass && !(seat == dealer && highest is null))   // a stuck dealer's bid says nothing
        readings.Add(new(seat.Number, (int)bid - share, double.PositiveInfinity, Alone: false));
      else if (bid == Bid.Pass && highest?.Seat != partner && (highest?.Bid ?? Bid.Pass) < Bid.Six)
        readings.Add(new(seat.Number, double.NegativeInfinity, (int)(highest?.Bid ?? Bid.Pass) + 1 - share, Alone: false));
    }
    return new(readings);
  }

  /// <summary>How far the hands in <paramref name="hands"/> (masks by seat) are from the bids read: 0 when they fit every one.</summary>
  public double Misfit(ReadOnlySpan<int> hands)
  {
    var misfit = 0.0;
    foreach (var reading in readings)
    {
      var hand = Cards(hands[reading.Seat]);
      if (reading.Alone)
      {
        misfit += Math.Max(0, Enum.GetValues<Suit>().Min(trump => HandStrength.Losers(hand, trump)) - HossLosers);
        continue;
      }

      var tricks = Enum.GetValues<Suit>().Max(trump => HandStrength.Tricks(hand, trump));
      misfit += Math.Max(0, reading.AtLeast - Slack - tricks) + Math.Max(0, tricks - (reading.Below + Slack));
    }
    return misfit;
  }

  /// <summary>
  /// Adds a guess of <paramref name="unseen"/> to <paramref name="hands"/> (as <see cref="Guess.Deal"/>, before any card
  /// is played), the first of <see cref="Tries"/> that fits the bids, else the one that fits best.
  /// </summary>
  public void Deal(int[] hands, int unseen, ReadOnlySpan<int> need, Random rng)
  {
    if (SaysNothing)
    {
      Guess.Deal(hands, unseen, need, rng);
      return;
    }

    var known = (int[])hands.Clone();
    var best = (int[])hands.Clone();
    var bestMisfit = double.PositiveInfinity;
    for (var attempt = 0; attempt < Tries && bestMisfit > 0; attempt++)
    {
      known.CopyTo(hands, 0);
      Guess.Deal(hands, unseen, need, rng);
      var misfit = Misfit(hands);
      if (misfit < bestMisfit)
      {
        bestMisfit = misfit;
        hands.CopyTo(best, 0);
      }
    }
    best.CopyTo(hands, 0);
  }

  private static List<Card> Cards(int mask) => [.. CardBits.Indices(mask).Select(i => CardBits.Cards[i])];
}
