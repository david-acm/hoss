namespace Hoss.Domain.Bots;

/// <summary>
/// The Hard bot's look-ahead: the rest of a hand played out quickly, on one guessed deal of the cards it cannot see. Cards
/// are bits (index = suit × 6 + rank), so a hand is an <see cref="int"/> mask and a whole hand plays out in a microsecond
/// or two. Every seat plays the same simple policy as <see cref="MediumBot"/> plays, from its own cards and the cards not
/// yet played: draw trumps with the best one left when its side has the bid, cash a card nobody can beat, leave a winning
/// partner alone, win as cheaply as it can, else throw its cheapest card. The rules are those of <see cref="Trumps"/>
/// (follow the led effective suit; trump, then the led suit, wins) and <see cref="HandScore"/> (a set hand ends at once).
/// </summary>
internal sealed class Playout
{
  public const int NoSeat = -1;

  private readonly TrumpTable _t;
  private readonly int[] _hands = new int[Seat.Count];
  private readonly int[] _trickCards = new int[Seat.Count];
  private readonly int[] _trickSeats = new int[Seat.Count];
  private int _trickCount;
  private int _leader;
  private int _unplayed;
  private readonly int _sittingOut;
  private readonly int _bidderTeam;
  private readonly int _bid;
  private int _bidderTricks;
  private int _tricksPlayed;

  /// <summary>A playout of one hand: its trump, who bid what, and who sits out.</summary>
  /// <param name="trump">Trump.</param>
  /// <param name="bidder">The seat that won the bid (its team scores).</param>
  /// <param name="bid">The winning bid's value: 1–6, 12 or 24.</param>
  /// <param name="sittingOut">The seat that sits out a lone hand, or <see cref="NoSeat"/>.</param>
  public Playout(Suit trump, int bidder, int bid, int sittingOut)
  {
    _t = TrumpTable.For(trump);
    _bidderTeam = bidder % 2;
    _bid = bid;
    _sittingOut = sittingOut;
  }

  /// <summary>Sets the cards in each seat's hand, the tricks so far and the trick in progress (led by <paramref name="leader"/>).</summary>
  public void Reset(ReadOnlySpan<int> hands, int leader, ReadOnlySpan<int> trickCards, int bidderTricks, int tricksPlayed)
  {
    hands.CopyTo(_hands);
    _unplayed = 0;
    foreach (var hand in hands)
      _unplayed |= hand;
    _leader = leader;
    _trickCount = trickCards.Length;
    for (var i = 0; i < trickCards.Length; i++)
    {
      _trickCards[i] = trickCards[i];
      _trickSeats[i] = i == 0 ? leader : Next(_trickSeats[i - 1]);
    }
    _bidderTricks = bidderTricks;
    _tricksPlayed = tricksPlayed;
  }

  /// <summary>The seat to play next.</summary>
  public int ToPlay => _trickCount == 0 ? _leader : Next(_trickSeats[_trickCount - 1]);

  /// <summary>The cards <paramref name="seat"/> may play now.</summary>
  public int Legal(int seat)
  {
    var hand = _hands[seat];
    if (_trickCount == 0)
      return hand;
    var following = hand & _t.SuitMask[_t.EffectiveSuit[_trickCards[0]]];
    return following != 0 ? following : hand;
  }

  /// <summary>Plays <paramref name="card"/> for the seat to play, then everyone's policy until the hand is over.</summary>
  /// <returns>The points of <paramref name="team"/> minus the other team's from this hand.</returns>
  public int PlayOut(int card, int team)
  {
    Play(card);
    while (!IsOver)
      Play(Policy(ToPlay));

    var points = HandScore.For(_bidderTeam == 0 ? Team.NorthSouth : Team.EastWest, _bid, _bidderTricks).Points;
    return team == _bidderTeam ? points : -points;
  }

  /// <summary>Plays everyone's policy to the end: the tricks the bidding side took.</summary>
  public int PlayOutTricks()
  {
    while (!IsOver)
      Play(Policy(ToPlay));
    return _bidderTricks;
  }

  private bool IsOver => HandScore.IsOver(_bid, _tricksPlayed, _bidderTricks) || _hands[ToPlay] == 0;

  private void Play(int card)
  {
    var seat = ToPlay;
    var bit = 1 << card;
    _hands[seat] &= ~bit;
    _unplayed &= ~bit;
    _trickSeats[_trickCount] = seat;
    _trickCards[_trickCount++] = card;
    if (_trickCount < (_sittingOut == NoSeat ? Seat.Count : Seat.Count - 1))
      return;

    var winner = _trickSeats[WinningIndex()];
    if (winner % 2 == _bidderTeam)
      _bidderTricks++;
    _tricksPlayed++;
    _leader = winner;
    _trickCount = 0;
  }

  private int WinningIndex()
  {
    var led = _t.EffectiveSuit[_trickCards[0]];
    var best = 0;
    for (var i = 1; i < _trickCount; i++)
      if (_t.Strength(_trickCards[i], led) > _t.Strength(_trickCards[best], led))
        best = i;
    return best;
  }

  private int Next(int seat)
  {
    var next = (seat + 1) % Seat.Count;
    return next == _sittingOut ? (next + 1) % Seat.Count : next;
  }

  // ── The policy every seat plays in a playout ──────────────────────────────────────────────────────────

  private int Policy(int seat)
  {
    var hand = _hands[seat];
    var legal = Legal(seat);
    if (_trickCount == 0)
      return Lead(seat, hand);

    var led = _t.EffectiveSuit[_trickCards[0]];
    var winning = WinningIndex();
    if (_trickSeats[winning] % 2 == seat % 2)
      return Cheapest(legal, led);

    var toBeat = _t.Strength(_trickCards[winning], led);
    var cheapestWinner = -1;
    for (var rest = legal; rest != 0; rest &= rest - 1)
    {
      var card = System.Numerics.BitOperations.TrailingZeroCount(rest);
      var strength = _t.Strength(card, led);
      if (strength > toBeat && (cheapestWinner < 0 || strength < _t.Strength(cheapestWinner, led)))
        cheapestWinner = card;
    }
    return cheapestWinner >= 0 ? cheapestWinner : Cheapest(legal, led);
  }

  private int Lead(int seat, int hand)
  {
    var others = _unplayed & ~hand;
    var myTrumps = hand & _t.TrumpMask;
    if (seat % 2 == _bidderTeam && myTrumps != 0 && (others & _t.TrumpMask) != 0)
    {
      var top = Strongest(myTrumps);
      if (_t.IsBoss(top, others))
        return top;
    }

    var bossSide = -1;
    for (var rest = hand & ~_t.TrumpMask; rest != 0; rest &= rest - 1)
    {
      var card = System.Numerics.BitOperations.TrailingZeroCount(rest);
      if (_t.IsBoss(card, others) && (bossSide < 0 || card % 6 > bossSide % 6))
        bossSide = card;
    }
    return bossSide >= 0 ? bossSide : Cheapest(hand, led: -1);
  }

  private int Strongest(int cards)
  {
    var best = -1;
    for (var rest = cards; rest != 0; rest &= rest - 1)
    {
      var card = System.Numerics.BitOperations.TrailingZeroCount(rest);
      if (best < 0 || _t.Power[card] > _t.Power[best])
        best = card;
    }
    return best;
  }

  /// <summary>The cheapest card to give up: weakest for this trick, then a side card before a trump, then the lowest rank.</summary>
  private int Cheapest(int cards, int led)
  {
    var best = -1;
    for (var rest = cards; rest != 0; rest &= rest - 1)
    {
      var card = System.Numerics.BitOperations.TrailingZeroCount(rest);
      if (best < 0 || _t.Cost(card, led) < _t.Cost(best, led))
        best = card;
    }
    return best;
  }
}

/// <summary>Card facts for one trump, by card index: effective suit, power, and the cards of each effective suit.</summary>
internal sealed class TrumpTable
{
  private static readonly TrumpTable[] Tables = [.. Enum.GetValues<Suit>().Select(s => new TrumpTable(s))];

  private TrumpTable(Suit trump)
  {
    Trump = (int)trump;
    for (var i = 0; i < Deck.Size; i++)
    {
      var card = CardBits.Cards[i];
      EffectiveSuit[i] = (int)Trumps.EffectiveSuit(card, trump);
      Power[i] = Trumps.Strength(card, trump);
      SuitMask[EffectiveSuit[i]] |= 1 << i;
    }
    TrumpMask = SuitMask[Trump];
  }

  public static TrumpTable For(Suit trump) => Tables[(int)trump];

  public int Trump { get; }

  public int[] EffectiveSuit { get; } = new int[Deck.Size];

  /// <summary><see cref="Trumps.Strength"/> with no suit led: trumps 10–30, side cards 1–6 by rank.</summary>
  public int[] Power { get; } = new int[Deck.Size];

  public int[] SuitMask { get; } = new int[4];

  public int TrumpMask { get; }

  /// <summary><see cref="Trumps.Strength"/> with <paramref name="led"/> (an effective suit) led.</summary>
  public int Strength(int card, int led) =>
    EffectiveSuit[card] == Trump ? Power[card] : EffectiveSuit[card] == led ? Power[card] : 0;

  /// <summary>How dear a card is to throw: its strength for the trick, then trumps above side cards, then rank.</summary>
  public int Cost(int card, int led) => (led < 0 ? 0 : Strength(card, led)) * 64 + Power[card];

  /// <summary>Nothing in <paramref name="others"/> of its effective suit beats it.</summary>
  public bool IsBoss(int card, int others)
  {
    for (var rest = others & SuitMask[EffectiveSuit[card]]; rest != 0; rest &= rest - 1)
      if (Power[System.Numerics.BitOperations.TrailingZeroCount(rest)] > Power[card])
        return false;
    return true;
  }
}

/// <summary>Cards as bit indices (suit × 6 + rank) and hands as masks.</summary>
internal static class CardBits
{
  public static Card[] Cards { get; } = [.. Enumerable.Range(0, Deck.Size).Select(i => new Card((Rank)(i % 6), (Suit)(i / 6)))];

  /// <summary>The whole deck.</summary>
  public const int All = (1 << Deck.Size) - 1;

  public static int Index(Card card) => (int)card.Suit * 6 + (int)card.Rank;

  public static int Mask(IEnumerable<Card> cards) => cards.Aggregate(0, (mask, card) => mask | 1 << Index(card));

  public static int Count(int mask) => System.Numerics.BitOperations.PopCount((uint)mask);

  public static IEnumerable<int> Indices(int mask)
  {
    for (var rest = mask; rest != 0; rest &= rest - 1)
      yield return System.Numerics.BitOperations.TrailingZeroCount(rest);
  }
}
