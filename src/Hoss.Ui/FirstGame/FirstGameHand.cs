using Hoss.Domain;

namespace Hoss.Ui.FirstGame;

/// <summary>
/// A trick of the first game as it is played: who leads, the cards clockwise from there, and whose card is the best one after
/// each of them (the last takes the trick).
/// </summary>
public sealed record FirstGameTrick(int Leader, IReadOnlyList<Card> Cards, IReadOnlyList<int> Best)
{
  public int Winner => Best[^1];
}

/// <summary>
/// One hand of the first game (the lesson behind the <c>TapAndSee</c> flag), written down in full: the deal, the bids, trump,
/// every card, who takes each trick and what it scores. Nothing here is worked out on the device: the app plays back what is
/// written, and <c>Hoss.Tests/FirstGame/FirstGameShould</c> plays the same moves through the game's own deciders and fails when
/// a rule, a winner or a score differs.
/// </summary>
public sealed record FirstGameHand
{
  /// <summary>The seats, clockwise. The dealers go 1, 2, 3, 0, as in any game.</summary>
  public const int Ada = 0, Cleo = 1, You = 2, Bix = 3;

  public required int Number { get; init; }

  public required int Dealer { get; init; }

  /// <summary>The bids in the order they are made.</summary>
  public required IReadOnlyList<(int Seat, Bid Bid)> Bids { get; init; }

  public required int Bidder { get; init; }

  public required Suit Trump { get; init; }

  public required IReadOnlyList<FirstGameTrick> Tricks { get; init; }

  /// <summary>Each seat's six cards, by seat.</summary>
  public required IReadOnlyList<IReadOnlyList<Card>> Dealt { get; init; }

  /// <summary>The seat that sits out while its partner plays alone, or null.</summary>
  public int? SittingOut { get; init; }

  /// <summary>What the bidding team scores.</summary>
  public required int Points { get; init; }

  /// <summary>The totals after this hand: yours, then theirs.</summary>
  public required (int Us, int Them) Totals { get; init; }

  public Bid Bid => Bids.First(b => b.Seat == Bidder).Bid;

  public static IReadOnlyList<FirstGameHand> All { get; } =
  [
    new()
    {
      Number = 1,
      Dealer = Cleo,
      Bids = [(You, Bid.Pass), (Bix, Bid.Pass), (Ada, Bid.Three), (Cleo, Bid.Pass)],
      Bidder = Ada,
      Trump = Suit.Hearts,
      Tricks =
      [
        Trick(Ada, "10D QD AD 9D", "0122"),
        Trick(You, "9C QC AC 10C", "2300"),
        Trick(Ada, "10S 9S QS AS", "0023"),
        Trick(Bix, "KS JS JC 9H", "3332"),
        Trick(You, "KD QH KH AH", "2301"),
        Trick(Cleo, "JD KC 10H JH", "1110"),
      ],
      Dealt = [Cards("10D AC 10S JS KH JH"), Cards("QD 10C 9S JC AH JD"), Cards("AD 9C QS 9H KD KC"), Cards("9D QC AS KS QH 10H")],
      Points = 4,
      Totals = (4, 0),
    },
    new()
    {
      Number = 2,
      Dealer = You,
      Bids = [(Bix, Bid.Pass), (Ada, Bid.Pass), (Cleo, Bid.Two), (You, Bid.Three)],
      Bidder = You,
      Trump = Suit.Spades,
      Tricks =
      [
        Trick(You, "JS 9S JC AS", "2222"),
        Trick(You, "AH 10H 9H QH", "2222"),
        Trick(You, "9D 10D KD AD", "2301"),
        Trick(Cleo, "KH 10S JH 9C", "1222"),
        Trick(You, "KS QS JD QD", "2222"),
        Trick(You, "AC KC 10C QC", "2222"),
      ],
      Dealt = [Cards("JC 9H KD 9C JD 10C"), Cards("AS QH AD KH QD QC"), Cards("JS AH 9D 10S KS AC"), Cards("9S 10H 10D JH QS KC")],
      Points = 5,
      Totals = (9, 0),
    },
    new()
    {
      Number = 3,
      Dealer = Bix,
      Bids = [(Ada, Bid.Pass), (Cleo, Bid.Four), (You, Bid.Pass), (Bix, Bid.Pass)],
      Bidder = Cleo,
      Trump = Suit.Clubs,
      Tricks =
      [
        Trick(Cleo, "JC 9C QC 10C", "1111"),
        Trick(Cleo, "KD AD 9D 10D", "1222"),
        Trick(You, "AS 9S 10S QS", "2222"),
        Trick(You, "10H QH AH KH", "2300"),
      ],
      Dealt = [Cards("10C 10D 10S AH JH JD"), Cards("JC KD QS KH AC KC"), Cards("9C AD AS 10H 9H QD"), Cards("QC 9D 9S QH JS KS")],
      Points = -4,
      Totals = (9, -4),
    },
    new()
    {
      Number = 4,
      Dealer = Ada,
      Bids = [(Cleo, Bid.Pass), (You, Bid.Hoss), (Bix, Bid.Pass), (Ada, Bid.Pass), (Cleo, Bid.Pass)],
      Bidder = You,
      Trump = Suit.Hearts,
      SittingOut = Ada,
      Tricks =
      [
        Trick(You, "JH 9H QH", "222"),
        Trick(You, "JD 10H 9D", "222"),
        Trick(You, "AH 9C 10C", "222"),
        Trick(You, "KH 10D QC", "222"),
        Trick(You, "AS 10S 9S", "222"),
        Trick(You, "KS QS JS", "222"),
      ],
      Dealt = [Cards("AC KC JC AD KD QD"), Cards("QH 9D 10C QC 9S JS"), Cards("JH JD AH KH AS KS"), Cards("9H 10H 9C 10D 10S QS")],
      Points = 12,
      Totals = (21, -4),
    },
  ];

  /// <summary>Who plays the <paramref name="place"/>th card of a trick <paramref name="leader"/> leads: clockwise, past the seat that sits out.</summary>
  public int SeatOf(int leader, int place)
  {
    var seat = leader;
    for (var i = 0; i < place; i++)
      do
        seat = (seat + 1) % Seat.Count;
      while (seat == SittingOut);
    return seat;
  }

  /// <param name="best">The seat with the best card after each card, a digit a card: "0122".</param>
  private static FirstGameTrick Trick(int leader, string cards, string best) => new(leader, Cards(cards), [.. best.Select(seat => seat - '0')]);

  private static IReadOnlyList<Card> Cards(string cards) => [.. cards.Split(' ').Select(Card.Parse)];
}
